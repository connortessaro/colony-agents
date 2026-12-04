using System.Linq;
using System.Text.Json;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class ChatRequestTests
    {
        private static JsonElement Request(string baseUrl)
        {
            var settings = new ModelSettings(baseUrl, "k", "glm-5.3-flash");
            return JsonDocument.Parse(ChatRequest.Build(settings, "SYSTEM TEXT", "USER TEXT")).RootElement;
        }

        [Fact]
        public void SendsOneSystemMessageThenOneUserMessage()
        {
            JsonElement messages = Request("https://api.z.ai/api/paas/v4").GetProperty("messages");

            Assert.Equal(2, messages.GetArrayLength());
            Assert.Equal("system", messages[0].GetProperty("role").GetString());
            Assert.Equal("SYSTEM TEXT", messages[0].GetProperty("content").GetString());
            Assert.Equal("user", messages[1].GetProperty("role").GetString());
            Assert.Equal("USER TEXT", messages[1].GetProperty("content").GetString());
        }

        [Fact]
        public void OffersEveryActionAsAFunctionToolAndLetsTheModelChoose()
        {
            JsonElement request = Request("https://api.openai.com/v1");

            string[] names = request.GetProperty("tools").EnumerateArray().Select(tool => tool.GetProperty("function").GetProperty("name").GetString()!).ToArray();
            Assert.Equal(new[] { "goto", "haul", "eat", "rest", "flee", "hunt", "designate", "note", "build", "zone", "bill", "work", "keep_going", "draft", "undraft", "attack", "take_shelter" }, names);
            Assert.All(request.GetProperty("tools").EnumerateArray(), tool => Assert.Equal("function", tool.GetProperty("type").GetString()));
            Assert.Equal("auto", request.GetProperty("tool_choice").GetString());
        }

        [Fact]
        public void ToolParametersListWhatEachActionNeeds()
        {
            JsonElement tools = Request("https://api.openai.com/v1").GetProperty("tools");
            JsonElement haul = tools.EnumerateArray().Single(tool => tool.GetProperty("function").GetProperty("name").GetString() == "haul").GetProperty("function").GetProperty("parameters");

            Assert.Equal("object", haul.GetProperty("type").GetString());
            Assert.Equal(new[] { "label", "x", "z" }, haul.GetProperty("required").EnumerateArray().Select(name => name.GetString()!).ToArray());
            Assert.Equal("integer", haul.GetProperty("properties").GetProperty("x").GetProperty("type").GetString());
            Assert.Equal("string", haul.GetProperty("properties").GetProperty("label").GetProperty("type").GetString());
        }

        [Fact]
        public void ZaiRequestsAskForLowReasoningAndOthersDoNot()
        {
            JsonElement zai = Request("https://api.z.ai/api/coding/paas/v4");
            JsonElement other = Request("https://api.openai.com/v1");

            Assert.Equal("low", zai.GetProperty("reasoning_effort").GetString());
            Assert.Equal("enabled", zai.GetProperty("thinking").GetProperty("type").GetString());
            Assert.False(other.TryGetProperty("reasoning_effort", out _));
            Assert.False(other.TryGetProperty("thinking", out _));
        }

        [Fact]
        public void IsNotStreamedAndCapsTheReply()
        {
            JsonElement request = Request("https://api.openai.com/v1");

            Assert.False(request.GetProperty("stream").GetBoolean());
            Assert.Equal(ChatRequest.MostReplyTokens, request.GetProperty("max_tokens").GetInt32());
            Assert.Equal("glm-5.3-flash", request.GetProperty("model").GetString());
        }

        [Fact]
        public void TheApiKeyIsNeverInTheBody()
        {
            string body = ChatRequest.Build(new ModelSettings("https://api.z.ai/api/paas/v4", "very-secret", "m"), "s", "u");

            Assert.DoesNotContain("very-secret", body);
        }
    }
}
