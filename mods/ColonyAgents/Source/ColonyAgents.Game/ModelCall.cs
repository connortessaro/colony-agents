using System;
using System.Diagnostics;
using System.Net.Http;
using System.Text;
using System.Threading;
using ColonyAgents.Core;

namespace ColonyAgents.Game
{
    public sealed record ModelCallResult(int Status, string Body, int LatencyMs, string TransportError);

    public static class ModelCall
    {
        private const int TimeoutMs = 60000;

        private static readonly HttpClient Client = new HttpClient { Timeout = TimeSpan.FromMilliseconds(TimeoutMs) };

        public static void Start(ModelSettings settings, string requestBody, Action<ModelCallResult> whenDone)
        {
            var thread = new Thread(() => whenDone(Run(settings, requestBody)));
            thread.IsBackground = true;
            thread.Start();
        }

        private static ModelCallResult Run(ModelSettings settings, string requestBody)
        {
            var timer = Stopwatch.StartNew();
            try
            {
                using (var message = new HttpRequestMessage(HttpMethod.Post, settings.ChatUrl))
                {
                    message.Headers.TryAddWithoutValidation("Authorization", "Bearer " + settings.ApiKey);
                    message.Headers.UserAgent.ParseAdd("ColonyAgents");
                    message.Content = new StringContent(requestBody, Encoding.UTF8, "application/json");
                    using (HttpResponseMessage response = Client.SendAsync(message).GetAwaiter().GetResult())
                    {
                        string body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                        return new ModelCallResult((int)response.StatusCode, body, (int)timer.ElapsedMilliseconds, "");
                    }
                }
            }
            catch (Exception error)
            {
                return new ModelCallResult(0, "", (int)timer.ElapsedMilliseconds, error.GetType().Name + ": " + error.Message);
            }
        }
    }
}
