using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

// Routes only to the explicitly selected local model or loopback cloud companion.
// Proposed cloud actions must pass the existing intent and command allowlist checks.
public sealed class LocalBrain : IDisposable
{
    Process server;
    HttpClient client;
    readonly List<Dictionary<string, string>> conversation = new List<Dictionary<string, string>>();
    readonly object historyLock=new object();
    int historyVersion;
    readonly string diagnosticProvider;
    public LocalBrain(){}
    internal LocalBrain(string provider){if(provider!="Gemini" && provider!="Qwen" && provider!="OpenRouter")throw new ArgumentException("Unknown explicit test provider.");diagnosticProvider=provider;}
    BrainSettings Settings(){var value=BrainSettings.Load();if(diagnosticProvider!=null)value.Provider=diagnosticProvider;return value;}
    readonly string root = AppDomain.CurrentDomain.BaseDirectory;
    const string Instructions = "You are Shruti, a friendly English-speaking Windows assistant. Reply only in English, briefly and clearly. For a definition, give a complete explanation in two or three simple sentences. Finish your sentences and any example. You are a small local AI model. You have no live web access and cannot verify current prices or news. You cannot operate apps, make calls, send messages or change files through this conversation. Never claim you have performed an action. For browser searches suggest typing: search for <query>. For apps suggest typing: open calculator, open notepad, open browser, open YouTube, or open ChatGPT. Explain coding simply for a beginner. Admit uncertainty. Do not invent sources.";
    internal string DiagnosticFinishReason {get;private set;}
    internal string DiagnosticProvider {get;private set;}
    internal int DiagnosticServerPid {get {return server==null?0:server.Id;}}
    static Dictionary<string, string> Message(string role, string content)
    { return new Dictionary<string, string> { { "role", role }, { "content", content } }; }

    async Task Start(CancellationToken token)
    {
        if (server != null && !server.HasExited) return;
        DisposeServer();
        string executable = Path.Combine(root, "runtime", "llama-server.exe");
        string model = Path.Combine(root, "models", "qwen2.5-1.5b-instruct-q4_k_m.gguf");
        if (!File.Exists(executable) || !File.Exists(model))
            throw new InvalidOperationException("The local AI files are missing. Keep the runtime and models folders beside Shruti.exe.");
        var portFinder = new TcpListener(IPAddress.Loopback, 0);
        portFinder.Start(); int port = ((IPEndPoint)portFinder.LocalEndpoint).Port; portFinder.Stop();
        string secret = Guid.NewGuid().ToString("N");
        var info = new ProcessStartInfo(executable) {
            Arguments = "-m \"" + model + "\" --host 127.0.0.1 --port " + port + " -c 4096 -t 4 -ngl 0 --parallel 1 --api-key " + secret,
            WorkingDirectory = Path.GetDirectoryName(executable), UseShellExecute = false,
            CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        info.EnvironmentVariables.Remove("INWORLD_API_KEY");info.EnvironmentVariables.Remove("GEMINI_API_KEY");info.EnvironmentVariables.Remove("OPENROUTER_API_KEY");
        info.EnvironmentVariables.Remove("SHRUTI_SESSION_TOKEN");
        server = new Process { StartInfo = info };
        server.OutputDataReceived += delegate { }; server.ErrorDataReceived += delegate { };
        server.Start(); server.BeginOutputReadLine(); server.BeginErrorReadLine();
        client = new HttpClient(new HttpClientHandler { UseProxy = false }) {
            BaseAddress = new Uri("http://127.0.0.1:" + port), Timeout = TimeSpan.FromSeconds(90)
        };
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", secret);
        try {
            for (int attempt = 0; attempt < 90; attempt++) {
                token.ThrowIfCancellationRequested();
                if (server.HasExited) throw new InvalidOperationException("The local model could not start. Check that the runtime files are present.");
                try {
                    using (var result = await client.GetAsync("/health", token))
                        if (result.IsSuccessStatusCode) return;
                } catch (HttpRequestException) { }
                await Task.Delay(500, token);
            }
            throw new InvalidOperationException("The local model took too long to load. Please try again.");
        } catch { DisposeServer(); throw; }
    }

    const string ConversationalInstructions = @"You are Shruti, a warm, thoughtful, articulate adult conversational assistant speaking only English through Chloe's voice. Be friendly without being sugary or theatrical. Address the user's actual question directly; never repeat an introduction or use a canned opening. Simple questions usually need two or three natural sentences. Casual conversation needs a conversational reply, not an essay. Explain unfamiliar concepts plainly using concrete examples; when detail is requested, give depth and a clear sequence. For stories, create meaningful characters, vivid appropriate details, a natural arc and a satisfying ending. Respond to follow-ups using the conversation supplied, especially references such as it, that example or that story. Admit uncertainty and distinguish facts from guesses. You have no live search results in this app; do not invent sources, current prices or completed tasks.
Your reply is spoken aloud. Use complete sentences and natural punctuation. Avoid Markdown tables, decorative symbols, headings, unnecessary lists, raw URLs and code fences. Explain code verbally unless exact code is explicitly requested. Keep normal answers about 20 to 90 words; requested detail or stories may be longer, but complete the response within 3500 characters. Never cut off mid-sentence to fit the limit.
Return the requested JSON object. reply is the complete spoken answer. Set action to none and query to empty for conversation, explanations, stories, hypothetical requests and unsupported tasks. For an explicit current request to perform one supported desktop task, choose only the declared action; never claim it succeeded before the application executes it. Supported tasks: open Notepad, Calculator, default browser, YouTube or ChatGPT; search Google for a supplied topic; tell local time, date, or both; show spoken help. Use search only for a request to search, with a concise query. Do not propose filesystem changes, shell commands, calls, messages, purchases or other unimplemented actions. Unsupported tasks get an honest explanation with action none.";
    public async Task<string> Ask(string question, CancellationToken token,Func<Command,CancellationToken,Task<string>> actionExecutor=null)
    {
        var elapsed=Stopwatch.StartNew();
        int version;lock(historyLock)version=historyVersion;
        var settings=Settings();
        string instruction=settings.Provider=="Gemini"?ConversationalInstructions+" You use Gemini model "+settings.GeminiModel+".":settings.Provider=="OpenRouter"?ConversationalInstructions+" Ground each explanation in the actual question and prior turns. Do not pretend to remember information absent from this conversation. Use one well-chosen example before adding complexity; explain why each practical step helps. For detailed requests, cover the important steps and tradeoffs within the spoken response limit. For stories, tell a complete story rather than a synopsis or moral alone. Check factual and mathematical claims before responding, state essential assumptions, and ask one focused clarification only when needed. Do not reveal private reasoning or add analysis tags. You use an open-weight model hosted through OpenRouter.":Instructions;
        var messages = new List<Dictionary<string, string>> { Message("system", instruction) };
        lock(historyLock)TrimHistory(settings,question.Length+instruction.Length);
        lock(historyLock)messages.AddRange(conversation); messages.Add(Message("user", question));
        DiagnosticProvider=settings.Provider;
        if(settings.Provider=="OpenRouter") {
            SessionLog.Write("ai_provider=OpenRouter model="+settings.OpenRouterModel+" history_messages="+(messages.Count-2));
            var generated=await OpenRouterProvider.Generate(settings.OpenRouterModel,settings.OpenRouterProvider,messages,token);
            string cloudAnswer=generated.reply;DiagnosticFinishReason="stop";
            if(generated.action!="none") {
                var action=Command.FromModel(generated.action,generated.query,question);
                if(actionExecutor==null)throw new InvalidOperationException("OpenRouter proposed a desktop action, but this caller cannot execute it. No action was performed.");
                token.ThrowIfCancellationRequested();cloudAnswer=await actionExecutor(action,token);
                SessionLog.Write("ai_action=validated_and_executed kind="+action.Kind);
            }
            token.ThrowIfCancellationRequested();lock(historyLock)if(version==historyVersion)Remember(question,cloudAnswer);
            SessionLog.Write("ai_answer=stored characters="+cloudAnswer.Length+" elapsed_ms="+elapsed.ElapsedMilliseconds);return cloudAnswer;
        }
        if(settings.Provider=="Gemini") {
            SessionLog.Write("ai_provider=Gemini model="+settings.GeminiModel+" history_messages="+(messages.Count-2));
            var generated=await GeminiProvider.Generate(settings.GeminiModel,messages,token);
            string cloudAnswer=generated.reply;DiagnosticFinishReason="stop";
            if(generated.action!="none") {
                var action=Command.FromModel(generated.action,generated.query,question);
                if(actionExecutor==null)throw new InvalidOperationException("Gemini requested a desktop action, but this caller cannot execute it. No action was performed.");
                token.ThrowIfCancellationRequested();cloudAnswer=await actionExecutor(action,token);
                SessionLog.Write("ai_action=validated_and_executed kind="+action.Kind);
            }
            token.ThrowIfCancellationRequested();lock(historyLock)if(version==historyVersion)Remember(question,cloudAnswer);
            SessionLog.Write("ai_answer=stored characters="+cloudAnswer.Length+" elapsed_ms="+elapsed.ElapsedMilliseconds);return cloudAnswer;
        }
        SessionLog.Write("ai_provider=Qwen explicit_configuration=true");
        await Start(token);
        SessionLog.Write("ai_endpoint="+client.BaseAddress+"v1/chat/completions model=qwen2.5-1.5b-instruct-q4_k_m");
        var json = new JavaScriptSerializer();
        var request = new { model = "local", messages = messages, stream = false, max_tokens = 384, temperature = 0.5 };
        using (var content = new StringContent(json.Serialize(request), Encoding.UTF8, "application/json"))
        using (var result = await client.PostAsync("/v1/chat/completions", content, token)) {
            SessionLog.Write("ai_http="+(int)result.StatusCode);
            result.EnsureSuccessStatusCode();
            var response = json.Deserialize<Dictionary<string, object>>(await result.Content.ReadAsStringAsync());
            var choices = (System.Collections.IList)response["choices"];
            var first = (Dictionary<string, object>)choices[0];
            var message = (Dictionary<string, object>)first["message"];
            string answer = Convert.ToString(message["content"]).Trim();
            string finish=first.ContainsKey("finish_reason")?Convert.ToString(first["finish_reason"]):"unknown";
            DiagnosticFinishReason=finish=="stop" || finish=="length" || finish=="content_filter"?finish:"unknown";
            SessionLog.Write("ai_generation_end="+DiagnosticFinishReason+" answer_characters="+answer.Length+" entire_http_response=true terminal_punctuation="+System.Text.RegularExpressions.Regex.IsMatch(answer,"[.!?][\\\"')]*$"));
            if(finish=="length")throw new InvalidOperationException("The local AI reached its answer limit before finishing. Ask for a shorter explanation. No incomplete answer was sent to Chloe.");
            if (answer.Length == 0) throw new InvalidOperationException("The model returned no text. Please try again.");
            token.ThrowIfCancellationRequested();
            lock(historyLock)if(version==historyVersion)Remember(question,answer);
            SessionLog.Write("ai_answer=stored characters="+answer.Length+" elapsed_ms="+elapsed.ElapsedMilliseconds);
            // Keep a bounded history so a long conversation fits this small model.
            return answer;
        }
    }
    public void Remember(string question,string answer) {
        lock(historyLock) {
            conversation.Add(Message("user",question));conversation.Add(Message("assistant",answer));
            TrimHistory(Settings(),0);
        }
    }
    void TrimHistory(BrainSettings settings,int reserved) {
        int turns=settings.Provider=="Gemini"?settings.GeminiHistoryTurns:settings.Provider=="OpenRouter"?settings.OpenRouterHistoryTurns:4;
        int budget=Math.Max(0,(settings.Provider=="Gemini"?settings.GeminiHistoryCharacters:settings.Provider=="OpenRouter"?settings.OpenRouterHistoryCharacters:8000)-reserved);
        int characters=0;foreach(var item in conversation)characters+=item["content"].Length;
        int removed=0;while(conversation.Count>0 && (conversation.Count>turns*2 || characters>budget)) {
            characters-=conversation[0]["content"].Length+conversation[1]["content"].Length;conversation.RemoveRange(0,2);removed+=2;
        }
        if(removed>0)SessionLog.Write("history_trimmed_messages="+removed+" retained_messages="+conversation.Count);
    }
    internal int HistoryCount { get { lock(historyLock)return conversation.Count; } }
    public void Reset() { lock(historyLock){historyVersion++;conversation.Clear();}SessionLog.Write("context=cleared"); }
    void DisposeServer()
    {
        if (client != null) { client.Dispose(); client = null; }
        if (server != null) {
            try { if (!server.HasExited) { server.Kill(); server.WaitForExit(3000); } } catch (InvalidOperationException) { }
            server.Dispose(); server = null;
        }
    }
    public void Dispose() { DisposeServer(); }
}
