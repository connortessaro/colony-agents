using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class ModelSettingsTests
    {
        [Fact]
        public void ReadsThreeKeysAndDropsTheTrailingSlash()
        {
            ModelSettings settings = ModelSettings.Parse(new[] { "baseUrl=https://api.z.ai/api/paas/v4/", "apiKey= secret-1 ", "model=glm-5.3-flash" });

            Assert.Equal("https://api.z.ai/api/paas/v4", settings.BaseUrl);
            Assert.Equal("secret-1", settings.ApiKey);
            Assert.Equal("glm-5.3-flash", settings.Model);
            Assert.Equal("https://api.z.ai/api/paas/v4/chat/completions", settings.ChatUrl);
        }

        [Fact]
        public void IgnoresLinesWithoutAKeyAndUnknownKeys()
        {
            ModelSettings settings = ModelSettings.Parse(new[] { "", "no equals sign", "=value", "other=1", "model=m" });

            Assert.Equal("m", settings.Model);
            Assert.Equal("", settings.ApiKey);
        }

        [Fact]
        public void ProblemNamesTheFirstMissingValue()
        {
            Assert.Equal("apiKey is empty in the conf file", ModelSettings.Parse(new[] { "baseUrl=u", "apiKey=", "model=m" }).Problem);
            Assert.Equal("baseUrl is missing in the conf file", ModelSettings.Parse(new[] { "apiKey=k", "model=m" }).Problem);
            Assert.Equal("model is missing in the conf file", ModelSettings.Parse(new[] { "baseUrl=u", "apiKey=k" }).Problem);
            Assert.Null(ModelSettings.Parse(new[] { "baseUrl=u", "apiKey=k", "model=m" }).Problem);
        }

        [Fact]
        public void PrintingTheSettingsNeverShowsTheKey()
        {
            ModelSettings settings = ModelSettings.Parse(new[] { "baseUrl=u", "apiKey=very-secret", "model=m" });

            Assert.DoesNotContain("very-secret", settings.ToString());
        }

        [Fact]
        public void TheServiceIsKnownByItsAddress()
        {
            Assert.Equal(ModelService.Zai, ModelSettings.Parse(new[] { "baseUrl=https://api.z.ai/api/coding/paas/v4" }).Service);
            Assert.Equal(ModelService.VercelAiGateway, ModelSettings.Parse(new[] { "baseUrl=https://ai-gateway.vercel.sh/v1" }).Service);
            Assert.Equal(ModelService.Other, ModelSettings.Parse(new[] { "baseUrl=https://api.openai.com/v1" }).Service);
        }
    }
}
