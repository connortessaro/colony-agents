using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class ThoughtLabelTests
    {
        [Fact]
        public void ALabelTheGameGaveIsKept()
        {
            Assert.Equal("Ate raw food", ThoughtLabel.From("Ate raw food", "ate raw", "AteRawFood"));
        }

        [Fact]
        public void ANullLabelFallsBackToTheDefinitionLabel()
        {
            Assert.Equal("ate raw", ThoughtLabel.From(null, "ate raw", "AteRawFood"));
        }

        [Fact]
        public void ABlankLabelFallsBackToTheDefinitionLabel()
        {
            Assert.Equal("ate raw", ThoughtLabel.From("  ", "ate raw", "AteRawFood"));
        }

        [Fact]
        public void NoLabelAnywhereFallsBackToTheDefinitionName()
        {
            Assert.Equal("AteRawFood", ThoughtLabel.From(null, null, "AteRawFood"));
            Assert.Equal("AteRawFood", ThoughtLabel.From("", "", "AteRawFood"));
        }
    }
}
