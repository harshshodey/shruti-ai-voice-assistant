using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

public sealed class BrainSettings {
    public string Provider {get;set;}
    public string GeminiModel {get;set;}
    public int GeminiHistoryTurns {get;set;}
    public int GeminiHistoryCharacters {get;set;}
    public string OpenRouterModel {get;set;}
    public string OpenRouterProvider {get;set;}
    public int OpenRouterHistoryTurns {get;set;}
    public int OpenRouterHistoryCharacters {get;set;}
    public BrainSettings(){Provider="Qwen";GeminiModel="gemini-3.8-flash";GeminiHistoryTurns=24;GeminiHistoryCharacters=60000;OpenRouterModel="dots-studio/dots-3-note-preview:free";OpenRouterProvider="atlas-cloud/fp8";OpenRouterHistoryTurns=24;OpenRouterHistoryCharacters=60000;}
    public static BrainSettings Load() {
        string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"brain-settings.json");
        var value=File.Exists(path)?new JavaScriptSerializer().Deserialize<BrainSettings>(File.ReadAllText(path)):new BrainSettings();
        if(value==null || (value.Provider!="Qwen" && value.Provider!="Gemini" && value.Provider!="OpenRouter"))throw new InvalidOperationException("Set Provider in brain-settings.json to Qwen, Gemini or OpenRouter. OpenRouter sends recognized text and included history to its external hosting provider; see OPENROUTER.md. No automatic provider switch is made.");
        if(!System.Text.RegularExpressions.Regex.IsMatch(value.GeminiModel??"",@"^gemini-[a-z0-9.-]+$"))throw new InvalidOperationException("Set a valid GeminiModel in brain-settings.json.");
        if(value.GeminiHistoryTurns<1 || value.GeminiHistoryTurns>100 || value.GeminiHistoryCharacters<4000 || value.GeminiHistoryCharacters>60000)throw new InvalidOperationException("Gemini history settings must be 1-100 turns and 4000-60000 characters.");
        if(value.Provider=="OpenRouter" && (value.OpenRouterModel!="dots-studio/dots-3-note-preview:free" || value.OpenRouterProvider!="atlas-cloud/fp8"))throw new InvalidOperationException("Use the reviewed free OpenRouter model and hosting route in OPENROUTER.md. No paid or automatic alternative is allowed.");
        if(value.OpenRouterHistoryTurns<1 || value.OpenRouterHistoryTurns>100 || value.OpenRouterHistoryCharacters<4000 || value.OpenRouterHistoryCharacters>60000)throw new InvalidOperationException("OpenRouter history settings must be 1-100 turns and 4000-60000 characters.");
        return value;
    }
}
public sealed class GeminiReply {
    public string reply {get;set;}
    public string action {get;set;}
    public string query {get;set;}
    public string model {get;set;}
}
// Desktop sends only text to the existing loopback server. No Google credential is read here.
public static class GeminiProvider {
    static readonly HttpClient client=new HttpClient(new HttpClientHandler{UseProxy=false}){Timeout=TimeSpan.FromSeconds(100)};
    public static Task<GeminiReply> Generate(string model,List<Dictionary<string,string>> messages,CancellationToken token){return GenerateWithClient(client,model,messages,token);}
    internal static async Task<GeminiReply> GenerateWithClient(HttpClient http,string model,List<Dictionary<string,string>> messages,CancellationToken token) {
        var json=new JavaScriptSerializer();
        using(var request=new HttpRequestMessage(HttpMethod.Post,"http://127.0.0.1:17861/ai")) {
            request.Headers.Add("X-Shruti-Client","winforms-v1");
            CompanionSession.Authenticate(request);
            request.Content=new StringContent(json.Serialize(new {model=model,messages=messages}),Encoding.UTF8,"application/json");
            HttpResponseMessage response;
            try{response=await http.SendAsync(request,token).ConfigureAwait(false);}
            catch(OperationCanceledException){token.ThrowIfCancellationRequested();throw new InvalidOperationException("Gemini took too long to reply. Try again later. No fallback was used.");}
            catch(HttpRequestException){throw new InvalidOperationException("Shruti's AI server is unavailable. Exit Shruti and reopen Start-Shruti.vbs. No switch to Qwen was made.");}
            using(response) {
                SessionLog.Write("gemini_backend_http="+(int)response.StatusCode+" model="+model);
                int upstream=0;IEnumerable<string> statuses;
                if(response.Headers.TryGetValues("X-Shruti-Gemini-Status",out statuses))foreach(var status in statuses)if(int.TryParse(status,out upstream) && upstream>=100 && upstream<=599)SessionLog.Write("gemini_http="+upstream);
                string body=await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                if(!response.IsSuccessStatusCode) {
                    string code="";try{var error=json.Deserialize<Dictionary<string,object>>(body);if(error.ContainsKey("error"))code=error["error"] as string;}catch{}
                    throw new InvalidOperationException(ErrorMessage(code,upstream>=100 && upstream<=599?upstream:(int)response.StatusCode));
                }
                GeminiReply answer;try{answer=json.Deserialize<GeminiReply>(body);}catch{throw new InvalidOperationException("The AI server returned invalid response data. No partial answer or fallback was used.");}
                if(answer==null || string.IsNullOrWhiteSpace(answer.reply) || answer.reply.Length>4000 || answer.model!=model)throw new InvalidOperationException("Gemini returned an invalid or oversized spoken answer. No partial answer or fallback was used.");
                return answer;
            }
        }
    }
    static string ErrorMessage(string code,int status) {
        switch(code) {
            case "SESSION_AUTH_REQUIRED":return "Shruti's local session is missing or expired. Exit Shruti and reopen Start-Shruti.vbs. Do not change your provider key.";
            case "GEMINI_NOT_CONFIGURED":return "Gemini is selected, but its server has no GEMINI_API_KEY. Save it in Windows User environment variables, then Exit Shruti and reopen Start-Shruti.vbs. Never paste it into chat or source code.";
            case "GEMINI_AUTH_FAILED":return "Google rejected the Gemini key or project access. Check the saved key and AI Studio project. No switch to Qwen was made.";
            case "GEMINI_MODEL_UNAVAILABLE":return "The configured Gemini model is unavailable to this Google project. Check model access in AI Studio. No fallback was used.";
            case "GEMINI_RATE_LIMIT":return "Gemini's project quota or rate limit was reached. Wait and check AI Studio's limits, or manually choose Qwen in brain-settings.json.";
            case "GEMINI_TIMED_OUT":return "Gemini took too long to reply. Please try again. No fallback was used.";
            case "GEMINI_NETWORK_FAILED":return "The AI server could not reach Gemini. Check your internet connection. No fallback was used.";
            case "GEMINI_UNAVAILABLE":return "Google's Gemini service is temporarily unavailable (HTTP "+status+"). Try again later. Your provider setting has not changed; no switch to Qwen was made.";
            case "GEMINI_REQUEST_REJECTED":return "Google rejected the Gemini request format or project configuration. Check the model setting and safe AI log. No fallback was used.";
            case "GEMINI_INCOMPLETE":return "Gemini did not finish this answer. Ask for a shorter response. An incomplete answer was not sent to Chloe.";
            case "GEMINI_BLOCKED":return "Gemini could not answer this request because it was blocked. Try another question.";
            default:return "Gemini request failed (HTTP "+status+"). Check Last error and the safe AI log. No provider switch was made.";
        }
    }
}
