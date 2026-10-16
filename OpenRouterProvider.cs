using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

public sealed class OpenRouterReply {
    public string reply {get;set;}
    public string action {get;set;}
    public string query {get;set;}
    public string model {get;set;}
    public string provider {get;set;}
    public string finishReason {get;set;}
}

// Only the companion server reads OPENROUTER_API_KEY. Selecting OpenRouter sends
// the recognized text and included conversation history to the disclosed cloud route.
public static class OpenRouterProvider {
    static readonly HttpClient client=new HttpClient(new HttpClientHandler{UseProxy=false}){Timeout=TimeSpan.FromSeconds(100)};
    public static Task<OpenRouterReply> Generate(string model,string provider,List<Dictionary<string,string>> messages,CancellationToken token) {
        return GenerateWithClient(client,model,provider,messages,token);
    }
    internal static async Task<OpenRouterReply> GenerateWithClient(HttpClient http,string model,string provider,List<Dictionary<string,string>> messages,CancellationToken token) {
        token.ThrowIfCancellationRequested();var json=new JavaScriptSerializer();
        using(var request=new HttpRequestMessage(HttpMethod.Post,"http://127.0.0.1:17861/ai/openrouter")) {
            request.Headers.Add("X-Shruti-Client","winforms-v1");
            CompanionSession.Authenticate(request);
            request.Content=new StringContent(json.Serialize(new{model=model,provider=provider,messages=messages}),Encoding.UTF8,"application/json");
            HttpResponseMessage response;
            try{response=await http.SendAsync(request,token).ConfigureAwait(false);}
            catch(OperationCanceledException){token.ThrowIfCancellationRequested();throw new InvalidOperationException("OpenRouter took too long to reply. Your selected provider is unchanged. Try later or choose Qwen yourself.");}
            catch(HttpRequestException){throw new InvalidOperationException("Shruti's companion server is unavailable. Exit Shruti and reopen Start-Shruti.vbs. No fallback was used.");}
            using(response) {
                int status=(int)response.StatusCode,upstreamStatus=0;IEnumerable<string> values;
                if(response.Headers.TryGetValues("X-Shruti-OpenRouter-Status",out values))foreach(var value in values){int upstream;if(int.TryParse(value,out upstream) && upstream>=100 && upstream<=599){status=upstream;upstreamStatus=upstream;}}
                SessionLog.Write("openrouter_backend_http="+(int)response.StatusCode+" upstream_http="+(upstreamStatus==0?"not_reported":upstreamStatus.ToString()));
                string body=await response.Content.ReadAsStringAsync().ConfigureAwait(false);token.ThrowIfCancellationRequested();
                if(!response.IsSuccessStatusCode) {
                    string code="";try{var error=json.Deserialize<Dictionary<string,object>>(body);if(error.ContainsKey("error"))code=error["error"] as string;}catch{}
                    throw new InvalidOperationException(ErrorMessage(code,status));
                }
                OpenRouterReply answer;try{answer=json.Deserialize<OpenRouterReply>(body);}catch{throw new InvalidOperationException("OpenRouter returned invalid response data. No incomplete answer was spoken.");}
                if(answer==null || string.IsNullOrWhiteSpace(answer.reply) || answer.reply.Length>4000 || answer.model!=model || answer.provider!=provider || answer.finishReason!="STOP")
                    throw new InvalidOperationException("OpenRouter returned an incomplete or unexpected model response. No fallback or partial speech was used.");
                return answer;
            }
        }
    }
    static string ErrorMessage(string code,int status) {
        switch(code) {
            case "SESSION_AUTH_REQUIRED":return "Shruti's local session is missing or expired. Exit Shruti and reopen Start-Shruti.vbs. Do not change your provider key.";
            case "OPENROUTER_NOT_CONFIGURED":return "OpenRouter is selected, but the server has no OPENROUTER_API_KEY. Save your key in Windows User environment variables, then Exit Shruti and reopen Start-Shruti.vbs. Never paste the key into chat or code.";
            case "OPENROUTER_AUTH_FAILED":return "OpenRouter rejected the key or account permissions. Check your OpenRouter key settings. No fallback was used.";
            case "OPENROUTER_PAYMENT_REQUIRED":return "OpenRouter reports an account or credit restriction. Shruti will not switch to a paid model. You can choose Qwen yourself.";
            case "OPENROUTER_MODEL_UNAVAILABLE":case "OPENROUTER_MODEL_NOT_APPROVED":return "The configured free OpenRouter model or hosting route is unavailable or has not been approved in this build. Check OPENROUTER.md; no model switch was made.";
            case "OPENROUTER_PRIVACY_UNAVAILABLE":return "OpenRouter could not serve this request using the configured privacy and free-price restrictions. Those restrictions were kept; no fallback was used.";
            case "OPENROUTER_RATE_LIMIT":return "OpenRouter's free request limit was reached. Wait before retrying, or manually choose Qwen. No paid route or fallback was used.";
            case "OPENROUTER_TIMED_OUT":return "OpenRouter took too long after bounded retries. Try later or choose Qwen yourself; your provider selection is unchanged.";
            case "OPENROUTER_NETWORK_FAILED":return "The server could not reach OpenRouter. Check your internet connection. No fallback was used.";
            case "OPENROUTER_UNAVAILABLE":return "OpenRouter's selected hosting service is temporarily unavailable (HTTP "+status+"). Bounded retries ended; no fallback was used.";
            case "OPENROUTER_REQUEST_REJECTED":return "OpenRouter rejected the request format or model settings. Check the safe server log and OPENROUTER.md. No fallback was used.";
            case "OPENROUTER_INCOMPLETE":return "OpenRouter did not finish the answer. Ask for a shorter response; no incomplete answer was sent to Chloe.";
            case "OPENROUTER_BLOCKED":return "OpenRouter could not answer this request because it was blocked. Try a different question.";
            case "OPENROUTER_INVALID_RESPONSE":return "OpenRouter returned unusable answer data. Nothing was sent to Chloe; no fallback was used.";
            default:return "OpenRouter request failed (HTTP "+status+"). Check Last error and the safe server log. Your provider selection is unchanged.";
        }
    }
}
