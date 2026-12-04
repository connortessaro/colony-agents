using System.IO;
using System.Xml;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class SafeTextTests
    {
        [Fact]
        public void ControlCharactersASaveFileCannotHoldAreDropped()
        {
            Assert.Equal("plan go east", SafeText.WithoutInvalidXml("plan\u0001 go east"));
        }

        [Fact]
        public void TabsAndLineBreaksStay()
        {
            Assert.Equal("a\tb\nc\r\n", SafeText.WithoutInvalidXml("a\tb\nc\r\n"));
        }

        [Fact]
        public void ATwoPartCharacterStays()
        {
            Assert.Equal("tree \U0001F332", SafeText.WithoutInvalidXml("tree \U0001F332"));
        }

        [Fact]
        public void HalfACharacterAndNonCharactersAreDropped()
        {
            Assert.Equal("abcd", SafeText.WithoutInvalidXml("a\ud800b\udc00c￿d"));
        }

        [Fact]
        public void EverySingleCharacterIsSafeToWriteAsXmlAfterCleaning()
        {
            for (int code = 0; code <= 0xFFFF; code++)
            {
                string cleaned = SafeText.WithoutInvalidXml(((char)code).ToString());
                var output = new StringWriter();
                using (XmlWriter writer = XmlWriter.Create(output, new XmlWriterSettings { Indent = true }))
                {
                    writer.WriteStartElement("note");
                    writer.WriteString(cleaned);
                    writer.WriteEndElement();
                }
            }
        }

        [Fact]
        public void ShortTextIsUnchanged()
        {
            Assert.Equal("abc", SafeText.Cap("abc", 10));
        }

        [Fact]
        public void LongTextIsCutToTheLimitWithThreeDotsAtTheEnd()
        {
            string capped = SafeText.Cap(new string('a', 300), 200);

            Assert.Equal(200, capped.Length);
            Assert.Equal(new string('a', 197) + "...", capped);
        }

        [Fact]
        public void CappingNeverSplitsATwoPartCharacter()
        {
            string capped = SafeText.Cap(new string('a', 196) + "\U0001F332" + "zzz", 200);

            Assert.Equal(new string('a', 196) + "...", capped);
        }
    }
}
