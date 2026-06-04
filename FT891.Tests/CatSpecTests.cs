using FT891.Core;
using Xunit;

namespace FT891.Tests
{
    public class CatSpecTests
    {
        [Fact]
        public void Spec_is_not_empty()
        {
            Assert.NotEmpty(CatSpec.ResponseLength);
        }

        [Fact]
        public void Every_command_key_maps_to_a_positive_length()
        {
            foreach (var kvp in CatSpec.ResponseLength)
                Assert.True(kvp.Value > 0, $"Command '{kvp.Key}' has non-positive length {kvp.Value}");
        }

        [Fact]
        public void Every_response_is_long_enough_for_prefix_and_terminator()
        {
            // A response must at least carry the 2-char prefix plus the ';'.
            foreach (var kvp in CatSpec.ResponseLength)
                Assert.True(kvp.Value >= 3, $"Command '{kvp.Key}' length {kvp.Value} cannot hold prefix + ';'");
        }

        [Theory]
        [InlineData("FA")]
        [InlineData("MD")]
        [InlineData("IF")]
        [InlineData("ID")]
        public void Lookup_is_case_insensitive(string key)
        {
            Assert.True(CatSpec.ResponseLength.ContainsKey(key));
            Assert.True(CatSpec.ResponseLength.ContainsKey(key.ToLowerInvariant()));
        }

        [Fact]
        public void Every_key_is_a_two_char_alpha_prefix()
        {
            foreach (var key in CatSpec.ResponseLength.Keys)
            {
                Assert.Equal(2, key.Length);
                Assert.True(char.IsLetter(key[0]) && char.IsLetter(key[1]), $"'{key}' is not alphabetic");
            }
        }
    }
}
