using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal static class WeatherSkill
{
    static readonly HttpClient http=new HttpClient(new HttpClientHandler { AllowAutoRedirect=false, UseCookies=false, SslProtocols=System.Security.Authentication.SslProtocols.Tls12 }) { MaxResponseContentBufferSize=128*1024 };
    static readonly Regex request=new Regex(@"^(?:(?:what(?:'s| is) (?:the )?|tell me (?:the )?)?(?:weather|forecast))(?: (?:for )?(?<day>today|tomorrow))?(?: (?:in|for) (?<city>.+?))?(?: (?<endDay>today|tomorrow))?$",RegexOptions.IgnoreCase);
    static readonly CultureInfo invariant=CultureInfo.InvariantCulture;

    internal static Command Parse(string text) {
        var match=request.Match(text);
        if(!match.Success)return null;
        string city=match.Groups["city"].Value.Trim();
        string day=match.Groups["day"].Success?match.Groups["day"].Value:match.Groups["endDay"].Value;
        if(city.Length<2 || city.Length>80 || !Regex.IsMatch(city,@"^[\p{L}\p{M} .,'-]+$") ||
            (match.Groups["day"].Success && match.Groups["endDay"].Success))return new Command("weather_location","");
        return new Command(day=="tomorrow"?"weather_tomorrow":"weather_today",city);
    }

    internal static async Task<string> Run(Command command,CancellationToken token) {
        token.ThrowIfCancellationRequested();
        if(command.Kind=="weather_location")return "Say the city when you ask, for example, what is the weather tomorrow in Nashik?";
        using(var limit=CancellationTokenSource.CreateLinkedTokenSource(token)) {
            limit.CancelAfter(TimeSpan.FromSeconds(10));
            try {
                string[] place=command.Value.Split(new[]{','},2);
                string name=place[0].Trim(), qualifier=place.Length==2?place[1].Trim():null;
                var locations=await Fetch("https://geocoding-api.open-meteo.com/v1/search?count=20&language=en&name="+Uri.EscapeDataString(command.Value),limit.Token);
                object results;
                var matches=new List<Dictionary<string,object>>();
                if(locations.TryGetValue("results",out results) && results is IList)
                    foreach(var entry in (IList)results) {
                        var row=entry as Dictionary<string,object>;
                        if(row!=null && Same(Field(row,"name"),name) &&
                            (qualifier==null || Same(Field(row,"admin1"),qualifier) || Same(Field(row,"country"),qualifier))) matches.Add(row);
                    }
                if(matches.Count==0)return "I couldn't find that city. Try the city name followed by its state or country.";
                if(matches.Count>1)return "I found more than one matching place. Try the city name followed by its state or country.";
                var location=matches[0];
                double lat=Coordinate(location,"latitude",90), lon=Coordinate(location,"longitude",180);
                var forecast=await Fetch("https://api.open-meteo.com/v1/forecast?latitude="+lat.ToString(invariant)+"&longitude="+lon.ToString(invariant)+
                    "&daily=temperature_2m_min,temperature_2m_max,precipitation_probability_max&timezone=auto&forecast_days=2&temperature_unit=celsius",limit.Token);
                token.ThrowIfCancellationRequested();
                var daily=(Dictionary<string,object>)forecast["daily"];
                bool tomorrow=command.Kind=="weather_tomorrow";
                int day=tomorrow?1:0;
                DateTime date;
                if(!DateTime.TryParseExact(Value(daily,"time",day) as string,"yyyy-MM-dd",invariant,DateTimeStyles.None,out date))
                    throw new FormatException();
                double low=Number(daily,"temperature_2m_min",day), high=Number(daily,"temperature_2m_max",day), chance=Number(daily,"precipitation_probability_max",day);
                if(low>high || low< -100 || high>70 || chance<0 || chance>100)throw new FormatException();
                string country=Field(location,"country");
                return "The Open-Meteo forecast for "+Field(location,"name")+(country.Length==0?"":", "+country)+", "+(tomorrow?"tomorrow":"today")+
                    ", "+date.ToString("dddd, MMMM d",invariant)+", is a low of "+low.ToString("0",invariant)+" and a high of "+high.ToString("0",invariant)+
                    " degrees Celsius, with a maximum hourly precipitation chance of "+chance.ToString("0",invariant)+" percent.";
            } catch(OperationCanceledException) {
                token.ThrowIfCancellationRequested();
                return "The weather service took too long. Please try again.";
            } catch(HttpRequestException) {
                token.ThrowIfCancellationRequested();
                return "I couldn't reach the weather service. Please try again later.";
            } catch(Exception ex) {
                if(!(ex is FormatException || ex is ArgumentException || ex is InvalidCastException || ex is KeyNotFoundException || ex is NullReferenceException || ex is InvalidOperationException))throw;
                token.ThrowIfCancellationRequested();
                return "The weather service did not return a complete forecast. Please try again later.";
            }
        }
    }

    static async Task<Dictionary<string,object>> Fetch(string url,CancellationToken token) {
        using(var response=await http.GetAsync(url,token)) {
            response.EnsureSuccessStatusCode();
            token.ThrowIfCancellationRequested();
            return new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(await response.Content.ReadAsStringAsync());
        }
    }
    static string Field(Dictionary<string,object> row,string key) {object v;return row.TryGetValue(key,out v)?v as string??"":"";}
    static bool Same(string a,string b) {return invariant.CompareInfo.Compare(a,b,CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace)==0;}
    static object Value(Dictionary<string,object> row,string key,int index) {return ((IList)row[key])[index];}
    static double Number(Dictionary<string,object> row,string key,int index) {return Numeric(Value(row,key,index));}
    static double Numeric(object value) {
        if(!(value is int || value is long || value is double || value is decimal))throw new FormatException();
        double result=Convert.ToDouble(value,invariant);
        if(double.IsNaN(result) || double.IsInfinity(result))throw new FormatException();
        return result;
    }
    static double Coordinate(Dictionary<string,object> row,string key,int limit) {
        var value=Numeric(row[key]);if(Math.Abs(value)>limit)throw new FormatException();return value;
    }
}
