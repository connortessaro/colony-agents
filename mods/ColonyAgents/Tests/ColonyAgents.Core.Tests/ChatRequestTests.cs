using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class ChatRequestTests
    {
        private static JsonElement Request(string baseUrl, bool personalActionsOnly = false, IReadOnlyList<string>? offeredNames = null, bool withUnlocks = false)
        {
            var settings = new ModelSettings(baseUrl, "k", "glm-5.3-flash");
            return JsonDocument.Parse(ChatRequest.Build(settings, "SYSTEM TEXT", "USER TEXT", personalActionsOnly, offeredNames, withUnlocks)).RootElement;
        }

        private static string[] ToolNames(JsonElement request)
        {
            return request.GetProperty("tools").EnumerateArray().Select(tool => tool.GetProperty("function").GetProperty("name").GetString()!).ToArray();
        }

        private static Dictionary<string, string> Descriptions(JsonElement request)
        {
            return request.GetProperty("tools").EnumerateArray()
                .ToDictionary(
                    tool => tool.GetProperty("function").GetProperty("name").GetString()!,
                    tool => tool.GetProperty("function").GetProperty("description").GetString()!);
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
            Assert.Equal(new[] { "goto", "haul", "eat", "rest", "flee", "hunt", "designate", "build", "zone", "bill", "work", "keep_going", "draft", "undraft", "attack", "take_shelter", "say", "equip", "wear", "look_soil", "start_farm" }, names);
            Assert.All(request.GetProperty("tools").EnumerateArray(), tool => Assert.Equal("function", tool.GetProperty("type").GetString()));
            Assert.Equal("auto", request.GetProperty("tool_choice").GetString());
        }

        [Fact]
        public void WithTheDefaultTheBodyOffersEveryKnownTool()
        {
            JsonElement request = Request("https://api.openai.com/v1");

            string[] names = request.GetProperty("tools").EnumerateArray().Select(tool => tool.GetProperty("function").GetProperty("name").GetString()!).ToArray();

            Assert.Equal(ActionTools.KnownNames.Split(", "), names);
        }

        [Fact]
        public void WithOnlyPersonalActionsTheBodyOffersJustThoseSevenInOrder()
        {
            JsonElement request = Request("https://api.openai.com/v1", personalActionsOnly: true);

            string[] names = request.GetProperty("tools").EnumerateArray().Select(tool => tool.GetProperty("function").GetProperty("name").GetString()!).ToArray();

            Assert.Equal(ActionTools.PersonalNames.Split(", "), names);
        }

        [Fact]
        public void OfferedNamesBuildExactlyThoseToolsInThatOrder()
        {
            JsonElement request = Request("https://api.openai.com/v1", offeredNames: new[] { "eat", "goto", "say", "rest" });

            Assert.Equal(new[] { "eat", "goto", "say", "rest" }, ToolNames(request));
        }

        [Fact]
        public void ANameThatIsNotAToolIsLeftOutAndOnlyPersonalActionsStillApplies()
        {
            Assert.Equal(new[] { "eat" }, ToolNames(Request("https://api.openai.com/v1", offeredNames: new[] { "eat", "dance" })));
            Assert.Equal(new[] { "goto", "eat" }, ToolNames(Request("https://api.openai.com/v1", personalActionsOnly: true, offeredNames: new[] { "goto", "draft", "eat", "say" })));
        }

        [Fact]
        public void WithUnlocksEightToolsGetOneMoreSentenceAndTheOthersKeepTheirs()
        {
            Dictionary<string, string> plain = Descriptions(Request("https://api.openai.com/v1"));
            Dictionary<string, string> withUnlocks = Descriptions(Request("https://api.openai.com/v1", withUnlocks: true));

            Assert.Equal(plain.Keys.ToArray(), withUnlocks.Keys.ToArray());
            Assert.Equal(8, withUnlocks.Keys.Count(name => withUnlocks[name] != plain[name]));
            foreach (string name in withUnlocks.Keys)
            {
                string unlocks = OfferedTools.Unlocks(name);
                Assert.Equal(unlocks.Length > 0 ? plain[name] + " " + unlocks : plain[name], withUnlocks[name]);
            }
        }

        [Fact]
        public void WithoutUnlocksNoDescriptionMentionsUnlocking()
        {
            foreach (string description in Descriptions(Request("https://api.openai.com/v1")).Values)
                Assert.DoesNotContain("unlock", description, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void WithNothingOfferedOrUnlockedTheBodyIsTheSameAsWithTheDefaults()
        {
            var settings = new ModelSettings("https://api.openai.com/v1", "k", "glm-5.3-flash");
            string body = ChatRequest.Build(settings, "SYSTEM TEXT", "USER TEXT");

            Assert.Equal(body, ChatRequest.Build(settings, "SYSTEM TEXT", "USER TEXT", personalActionsOnly: false, offeredNames: null, withUnlocks: false));
            Assert.Equal(body, ChatRequest.Build(settings, "SYSTEM TEXT", "USER TEXT", offeredNames: ActionTools.Names()));
        }

        [Fact]
        public void ToolParametersListWhatEachActionNeeds()
        {
            JsonElement tools = Request("https://api.openai.com/v1").GetProperty("tools");
            JsonElement haul = tools.EnumerateArray().Single(tool => tool.GetProperty("function").GetProperty("name").GetString() == "haul").GetProperty("function").GetProperty("parameters");

            Assert.Equal("object", haul.GetProperty("type").GetString());
            Assert.Equal(new[] { "thought", "label", "x", "z" }, haul.GetProperty("required").EnumerateArray().Select(name => name.GetString()!).ToArray());
            Assert.Equal("integer", haul.GetProperty("properties").GetProperty("x").GetProperty("type").GetString());
            Assert.Equal("string", haul.GetProperty("properties").GetProperty("label").GetProperty("type").GetString());
        }

        [Fact]
        public void EveryToolRequiresAThoughtAndOffersAPlan()
        {
            JsonElement tools = Request("https://api.openai.com/v1").GetProperty("tools");

            Assert.Equal(21, tools.GetArrayLength());
            Assert.All(tools.EnumerateArray(), tool =>
            {
                JsonElement parameters = tool.GetProperty("function").GetProperty("parameters");
                string[] required = parameters.GetProperty("required").EnumerateArray().Select(name => name.GetString()!).ToArray();
                Assert.Contains("thought", required);
                Assert.DoesNotContain("plan", required);
                Assert.Equal("string", parameters.GetProperty("properties").GetProperty("thought").GetProperty("type").GetString());
                Assert.Equal("string", parameters.GetProperty("properties").GetProperty("plan").GetProperty("type").GetString());
            });
        }

        [Fact]
        public void OnlyKeepGoingOffersAboutMe()
        {
            JsonElement tools = Request("https://api.openai.com/v1").GetProperty("tools");

            foreach (JsonElement tool in tools.EnumerateArray())
            {
                JsonElement function = tool.GetProperty("function");
                string name = function.GetProperty("name").GetString()!;
                bool offered = function.GetProperty("parameters").GetProperty("properties").TryGetProperty("about_me", out JsonElement aboutMe);
                Assert.True((name == "keep_going") == offered, name + (offered ? " offers about_me" : " does not offer about_me"));
                if (!offered)
                    continue;
                Assert.Equal("string", aboutMe.GetProperty("type").GetString());
                Assert.DoesNotContain("about_me", function.GetProperty("parameters").GetProperty("required").EnumerateArray().Select(required => required.GetString()!));
            }
        }

        [Fact]
        public void ThoughtPlanAndAboutMeHaveNoDescriptionAndOtherParametersKeepTheirs()
        {
            JsonElement tools = Request("https://api.openai.com/v1").GetProperty("tools");

            foreach (JsonElement tool in tools.EnumerateArray())
            {
                string name = tool.GetProperty("function").GetProperty("name").GetString()!;
                JsonElement properties = tool.GetProperty("function").GetProperty("parameters").GetProperty("properties");
                foreach (JsonProperty property in properties.EnumerateObject())
                {
                    bool hasDescription = property.Value.TryGetProperty("description", out _);
                    if (property.Name is "thought" or "plan" or "about_me")
                        Assert.False(hasDescription, name + " " + property.Name + " has a description");
                    else
                        Assert.True(hasDescription, name + " " + property.Name + " has no description");
                }
            }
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
