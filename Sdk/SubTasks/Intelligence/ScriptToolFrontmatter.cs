namespace Skyline.DataMiner.Sdk.SubTasks.Intelligence
{
    using System.Collections.Generic;

    using YamlDotNet.Serialization;

    internal sealed class ScriptToolFrontmatter : Frontmatter
    {
        [YamlMember(Alias = "scriptName")]
        public string ScriptName { get; set; }

        [YamlMember(Alias = "inputArguments")]
        public List<ScriptToolInputArgument> InputArguments { get; set; }
    }

    internal sealed class ScriptToolInputArgument
    {
        [YamlMember(Alias = "name")]
        public string Name { get; set; }
    }
}
