using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;

namespace AgentBridge.Core
{
    public sealed class HttpServer : IDisposable
    {
        private const int LargestBody = 1024 * 1024;

        private readonly McpServer server;
        private readonly HttpListener listener = new HttpListener();
        private readonly Action<string> log;
        private Thread? loop;

        public HttpServer(McpServer server, int port, Action<string> log)
        {
            this.server = server;
            this.log = log;
            Port = port;
            listener.Prefixes.Add("http://127.0.0.1:" + port + "/");
        }

        public int Port { get; }

        public void Start()
        {
            listener.Start();
            loop = new Thread(AcceptRequests) { IsBackground = true, Name = "AgentBridge listener" };
            loop.Start();
        }

        public void Dispose()
        {
            try
            {
                listener.Stop();
                listener.Close();
            }
            catch (ObjectDisposedException)
            {
            }
        }

        private void AcceptRequests()
        {
            while (listener.IsListening)
            {
                HttpListenerContext context;
                try
                {
                    context = listener.GetContext();
                }
                catch (Exception stopped) when (stopped is HttpListenerException || stopped is ObjectDisposedException || stopped is InvalidOperationException)
                {
                    return;
                }
                ThreadPool.QueueUserWorkItem(_ => Serve(context));
            }
        }

        private void Serve(HttpListenerContext context)
        {
            try
            {
                HttpAnswer answer = Answer(context.Request);
                HttpListenerResponse response = context.Response;
                response.StatusCode = answer.Status;
                if (answer.Status == 405)
                {
                    response.AddHeader("Allow", "POST");
                }
                if (answer.Body != null)
                {
                    byte[] bytes = Encoding.UTF8.GetBytes(answer.Body.ToString());
                    response.ContentType = "application/json; charset=utf-8";
                    response.ContentLength64 = bytes.Length;
                    response.OutputStream.Write(bytes, 0, bytes.Length);
                }
                else
                {
                    response.ContentLength64 = 0;
                }
            }
            catch (Exception crash)
            {
                log("A request failed: " + crash);
            }
            finally
            {
                try
                {
                    context.Response.Close();
                }
                catch (Exception)
                {
                }
            }
        }

        private HttpAnswer Answer(HttpListenerRequest request)
        {
            if (request.ContentLength64 > LargestBody)
            {
                return new HttpAnswer(413, null);
            }
            StringBuilder body = new StringBuilder();
            using (StreamReader reader = new StreamReader(request.InputStream, Encoding.UTF8))
            {
                char[] chunk = new char[8192];
                int read;
                while ((read = reader.Read(chunk, 0, chunk.Length)) > 0)
                {
                    body.Append(chunk, 0, read);
                    if (body.Length > LargestBody)
                    {
                        return new HttpAnswer(413, null);
                    }
                }
            }
            Dictionary<string, string> headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string? name in request.Headers.AllKeys)
            {
                if (name != null)
                {
                    headers[name] = request.Headers[name] ?? "";
                }
            }
            return server.Handle(new HttpCall(request.HttpMethod, request.Url?.AbsolutePath ?? "/", headers, body.ToString()));
        }
    }
}
