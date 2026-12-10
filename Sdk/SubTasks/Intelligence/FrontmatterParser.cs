namespace Skyline.DataMiner.Sdk.SubTasks.Intelligence
{
    using System;

    using YamlDotNet.Serialization;
    using YamlDotNet.Serialization.NamingConventions;

    internal static class FrontmatterParser
    {
        private static readonly IDeserializer Deserializer = new DeserializerBuilder()
            .WithNamingConvention(CamelCaseNamingConvention.Instance)
            .IgnoreUnmatchedProperties()
            .Build();

        internal static TFrontmatter Parse<TFrontmatter>(string content)
            where TFrontmatter : Frontmatter, new()
        {
            if (!content.StartsWith("---"))
            {
                throw new FrontmatterParseException("Document must start with YAML frontmatter (---)");
            }

            var parts = content.Split(new[] { "---" }, 3, StringSplitOptions.None);

            if (parts.Length < 3)
            {
                throw new FrontmatterParseException("Frontmatter not properly closed with ---");
            }

            var frontmatterStr = parts[1];

            try
            {
                return Deserializer.Deserialize<TFrontmatter>(frontmatterStr)
                    ?? new TFrontmatter();
            }
            catch (Exception ex)
            {
                throw new FrontmatterParseException($"Invalid YAML in frontmatter: {ex.Message}", ex);
            }
        }
    }
}
