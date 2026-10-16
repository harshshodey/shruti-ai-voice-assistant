using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

// Public, fixed test inputs only. Private evaluation output stays in the supplied
// work directory, outside the application/package allowlist.
internal static class ProviderDiagnostics {
    internal static string Contract() {
        var settings=BrainSettings.Load();
        if(settings.Provider!="Qwen")throw new InvalidOperationException("Keep Qwen selected until the alternative passes live testing.");
        var messages=new System.Collections.Generic.List<System.Collections.Generic.Dictionary<string,string>>{
            new System.Collections.Generic.Dictionary<string,string>{{"role","system"},{"content","Reply in English."}},
            new System.Collections.Generic.Dictionary<string,string>{{"role","user"},{"content","Explain a variable."}},
            new System.Collections.Generic.Dictionary<string,string>{{"role","assistant"},{"content","It is a named place for a value."}},
            new System.Collections.Generic.Dictionary<string,string>{{"role","user"},{"content","Give me an example of that."}}
        };
        foreach(string scenario in new[]{"success","OPENROUTER_NOT_CONFIGURED","OPENROUTER_AUTH_FAILED","OPENROUTER_PAYMENT_REQUIRED","OPENROUTER_PRIVACY_UNAVAILABLE","OPENROUTER_RATE_LIMIT","OPENROUTER_TIMED_OUT","OPENROUTER_UNAVAILABLE","bad-model","empty","incomplete"}) {
            var handler=new OpenRouterContractHandler(scenario);
            using(var client=new System.Net.Http.HttpClient(handler)) {
                bool failed=false;try {var answer=OpenRouterProvider.GenerateWithClient(client,settings.OpenRouterModel,settings.OpenRouterProvider,messages,CancellationToken.None).GetAwaiter().GetResult();if(answer.reply!="A variable can hold your score.")throw new Exception("Unexpected parsed reply");}
                catch(InvalidOperationException ex){failed=true;if(ex.Message.Contains("private-provider-detail"))throw new Exception("Provider body leaked");}
                if(failed!=(scenario!="success") || handler.Calls!=1)throw new Exception("Desktop OpenRouter error/response contract failed: "+scenario);
            }
        }
        using(var cancelled=new CancellationTokenSource()) {
            cancelled.Cancel();var handler=new OpenRouterContractHandler("success");
            using(var client=new System.Net.Http.HttpClient(handler)) {
                bool stopped=false;try{OpenRouterProvider.GenerateWithClient(client,settings.OpenRouterModel,settings.OpenRouterProvider,messages,cancelled.Token).GetAwaiter().GetResult();}catch(OperationCanceledException){stopped=true;}
                if(!stopped || handler.Calls!=0)throw new Exception("Cancelled desktop request contacted backend");
            }
        }
        return "OpenRouter desktop contract passed: loopback-only requests without credentials, four-message follow-up context, complete structured reply validation, safe missing-key/auth/payment/privacy/rate/timeout/service errors, wrong-model/empty/incomplete rejection, and cancellation before sending. Mock responses only; no live OpenRouter or TTS claim. Qwen remains selected.";
    }
    internal static readonly string[] Prompts={
        "Explain what an application means in programming in two clear sentences.",
        "Explain how a variable works to someone who has never programmed. Use one everyday analogy.",
        "Using that same analogy, explain what happens when the value changes.",
        "Tell an engaging complete story in about 100 words about a student who solves a problem by learning programming.",
        "I have one hour a day and no budget. Give me a practical seven-day plan to learn basic programming, in about 120 words."
    };
    sealed class Turn {
        public string Answer,Error;
        public readonly Stopwatch Clock=new Stopwatch();
        public double GenerationSeconds=-1,FirstPlaybackSeconds=-1,TotalSeconds;
        public float Peak;
        public long Decoded,Delivered;
        public int History;
        public bool Completed;
    }
    internal static string CompareQwen(string report) {
        var output=new StringBuilder("Private local Qwen comparison — fixed public prompts. Times include model startup on the first prompt. No OpenRouter request or speech synthesis is performed in this text comparison.\n\n");
        int passed=0;
        using(var brain=new LocalBrain("Qwen"))for(int i=0;i<Prompts.Length;i++) {
            var watch=Stopwatch.StartNew();output.AppendLine("Prompt "+(i+1)+": "+Prompts[i]);
            try {
                string answer=brain.Ask(Prompts[i],CancellationToken.None).GetAwaiter().GetResult();
                if(brain.DiagnosticProvider!="Qwen" || string.IsNullOrWhiteSpace(answer) || brain.DiagnosticFinishReason!="stop")throw new InvalidOperationException("Expected a complete actual Qwen reply.");
                output.AppendLine("Answer: "+answer);passed++;
            } catch(Exception ex){output.AppendLine("Error: "+ex.Message);}
            output.AppendLine("Elapsed seconds: "+watch.Elapsed.TotalSeconds.ToString("F2")+"; retained history messages: "+brain.HistoryCount+"; fresh Chloe playback: not run in this text comparison.\n");
            File.WriteAllText(report,output.ToString());
        }
        output.AppendLine("Complete real Qwen answers: "+passed+"/5. Saved provider choice was not changed by this test.");
        return output.ToString();
    }
    internal static string OpenRouterLive(string report) {
        var records=new Turn[Prompts.Length];for(int i=0;i<records.Length;i++)records[i]=new Turn();
        int current=-1;bool hidden=false;string pipelineError=null;
        // The explicit test override avoids changing the user's working Qwen setting.
        Shruti form=null;
        using(form=new Shruti(async token=> {
            if(current>=0 && current<records.Length) {
                var done=records[current];done.Answer=form.DiagnosticLastAnswer;
                done.Decoded=form.DiagnosticDecodedAudioBytes;done.Delivered=form.DiagnosticDeliveredAudioBytes;
                done.History=form.DiagnosticHistoryCount;done.TotalSeconds=done.Clock.Elapsed.TotalSeconds;
                done.Completed=form.DiagnosticProvider=="OpenRouter" && !string.IsNullOrWhiteSpace(done.Answer) && done.Decoded>0 && done.Decoded==done.Delivered && done.FirstPlaybackSeconds>=0 && done.Peak>0.01f && done.History==(current+1)*2;
                if(!done.Completed)throw new InvalidOperationException("OpenRouter text, full decoded-audio playback, orb reaction or conversation memory check failed.");
            }
            current++;
            if(current>=Prompts.Length){await Task.Delay(TimeSpan.FromSeconds(SpeechTurn.FollowupSeconds),token);return "";}
            records[current].Clock.Start();await Task.Delay(250,token);return Prompts[current];
        },null,null,"OpenRouter")) {
            form.Show();Application.DoEvents();var pending=form.DiagnosticRequest();var budget=Stopwatch.StartNew();
            while(!pending.IsCompleted && budget.Elapsed.TotalSeconds<900) {
                if(current>=0 && current<records.Length) {
                    var turn=records[current];
                    if(form.DiagnosticLastRequest==Prompts[current] && !string.IsNullOrWhiteSpace(form.DiagnosticLastAnswer)) {
                        turn.Answer=form.DiagnosticLastAnswer;
                        if(turn.GenerationSeconds<0)turn.GenerationSeconds=turn.Clock.Elapsed.TotalSeconds;
                    }
                    if(form.DiagnosticState==AssistantState.SPEAKING && turn.FirstPlaybackSeconds<0)turn.FirstPlaybackSeconds=turn.Clock.Elapsed.TotalSeconds;
                    turn.Peak=Math.Max(turn.Peak,form.DiagnosticAmplitude);
                }
                if(form.DiagnosticConversationState!=ConversationState.HIDDEN && !form.Visible)throw new InvalidOperationException("Orb disappeared during an active conversation.");
                Application.DoEvents();Thread.Sleep(10);
            }
            if(!pending.IsCompleted){pipelineError="Diagnostic exceeded its bounded 15-minute session limit.";form.DiagnosticCancel();}
            else {pending.GetAwaiter().GetResult();if(form.DiagnosticError!="No errors.")pipelineError=form.DiagnosticError;}
            hidden=!form.Visible && form.DiagnosticState==AssistantState.IDLE && form.DiagnosticConversationState==ConversationState.HIDDEN;
            if(pipelineError!=null && current>=0 && current<records.Length)records[current].Error=pipelineError;
        }
        int completed=0;var output=new StringBuilder("Private OpenRouter live evaluation — fixed public prompts through the existing conversation, Inworld Chloe, Windows audio output and orb. No physical microphone or Alt keypress is simulated as a real human test.\n\n");
        for(int i=0;i<records.Length;i++) {
            var item=records[i];if(item.Completed)completed++;
            output.AppendLine("Prompt "+(i+1)+": "+Prompts[i]);
            output.AppendLine("Answer: "+(item.Answer??"No generated answer received."));
            output.AppendLine("Generation seconds: "+item.GenerationSeconds.ToString("F2")+"; first playback seconds: "+item.FirstPlaybackSeconds.ToString("F2")+"; total turn seconds: "+item.TotalSeconds.ToString("F2")+"; orb peak: "+item.Peak.ToString("F3"));
            output.AppendLine("Decoded audio bytes: "+item.Decoded+"; delivered audio bytes: "+item.Delivered+"; retained history messages: "+item.History+"; complete reply/playback: "+item.Completed+".");
            if(item.Error!=null)output.AppendLine("Error: "+item.Error);
            if(!item.Clock.IsRunning)output.AppendLine("Not attempted because the preceding pipeline did not complete.");
            output.AppendLine();
        }
        output.AppendLine("Completed turns: "+completed+"/5; final hidden idle: "+hidden+". Fresh synthesis must also match the server stream_complete records. Windows audio delivery does not by itself prove that a human heard it.");
        File.WriteAllText(report,output.ToString());
        if(completed!=5 || !hidden)throw new InvalidOperationException("OpenRouter live evaluation is incomplete. See the private evaluation report for stage results.");
        return output.ToString();
    }
}

internal sealed class OpenRouterContractHandler : System.Net.Http.HttpMessageHandler {
    readonly string scenario;internal int Calls;
    internal OpenRouterContractHandler(string value){scenario=value;}
    protected override async Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage request,CancellationToken token) {
        Calls++;token.ThrowIfCancellationRequested();
        if(!request.RequestUri.IsLoopback || request.RequestUri.AbsolutePath!="/ai/openrouter" || request.Headers.Authorization!=null || !request.Headers.Contains("X-Shruti-Client"))throw new Exception("Desktop key isolation failed");
        var json=new System.Web.Script.Serialization.JavaScriptSerializer();
        var body=json.Deserialize<System.Collections.Generic.Dictionary<string,object>>(await request.Content.ReadAsStringAsync().ConfigureAwait(false));
        var messages=body["messages"] as System.Collections.IList;
        if(messages==null || messages.Count!=4 || (string)((System.Collections.Generic.Dictionary<string,object>)messages[3])["content"]!="Give me an example of that.")throw new Exception("Follow-up history was lost");
        bool failure=scenario.StartsWith("OPENROUTER_");
        string text=failure?json.Serialize(new{error=scenario,ignored="private-provider-detail"}):json.Serialize(new{reply=scenario=="empty"?"":"A variable can hold your score.",action="none",query="",model=scenario=="bad-model"?"unapproved/model":body["model"],provider=body["provider"],finishReason=scenario=="incomplete"?"length":"STOP"});
        return new System.Net.Http.HttpResponseMessage(failure?System.Net.HttpStatusCode.BadGateway:System.Net.HttpStatusCode.OK){Content=new System.Net.Http.StringContent(text)};
    }
}
