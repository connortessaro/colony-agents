using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public enum ModelService { Other, Zai, VercelAiGateway }

    public sealed record ModelSettings(string BaseUrl, string ApiKey, string Model)
    {
        public static ModelSettings Parse(IEnumerable<string> lines)
        {
            string baseUrl = "";
            string apiKey = "";
            string model = "";
            foreach (string line in lines)
            {
                int split = line.IndexOf('=');
                if (split < 1)
                    continue;
                string key = line.Substring(0, split).Trim();
                string value = line.Substring(split + 1).Trim();
                if (key == "baseUrl") baseUrl = value.TrimEnd('/');
                if (key == "apiKey") apiKey = value;
                if (key == "model") model = value;
            }
            return new ModelSettings(baseUrl, apiKey, model);
        }

        public string? Problem
        {
            get
            {
                if (ApiKey.Length == 0) return "apiKey is empty in the conf file";
                if (BaseUrl.Length == 0) return "baseUrl is missing in the conf file";
                if (Model.Length == 0) return "model is missing in the conf file";
                return null;
            }
        }

        public string ChatUrl => BaseUrl + "/chat/completions";

        public ModelService Service =>
            BaseUrl.Contains("api.z.ai") ? ModelService.Zai
            : BaseUrl.Contains("ai-gateway.vercel.sh") ? ModelService.VercelAiGateway
            : ModelService.Other;

        public override string ToString()
        {
            return "ModelSettings { BaseUrl = " + BaseUrl + ", Model = " + Model + ", ApiKey = hidden }";
        }
    }
}
