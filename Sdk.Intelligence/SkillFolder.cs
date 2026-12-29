namespace Skyline.DataMiner.Sdk.Intelligence
{
    using System.Collections.Generic;

    /// <summary>
    /// Represents a skill folder: a subfolder of <c>Skills</c> containing a <c>SKILL.md</c> file and the reference files (resources) of that skill.
    /// </summary>
    internal sealed class SkillFolder
    {
        public SkillFolder(Helper.IntelligenceSourceFile skillFile, IReadOnlyCollection<Helper.IntelligenceSourceFile> references)
        {
            SkillFile = skillFile;
            References = references;
        }

        /// <summary>
        /// Gets the <c>SKILL.md</c> file that defines the skill.
        /// </summary>
        public Helper.IntelligenceSourceFile SkillFile { get; }

        /// <summary>
        /// Gets the reference files of the skill.
        /// </summary>
        public IReadOnlyCollection<Helper.IntelligenceSourceFile> References { get; }

        /// <summary>
        /// Gets the path of the specified reference file relative to this skill folder, using <c>\</c> separators.
        /// </summary>
        public string GetPathInSkillFolder(Helper.IntelligenceSourceFile reference)
        {
            var skillFilePath = Normalize(SkillFile.RelativePath);
            var skillDirectoryLength = skillFilePath.LastIndexOf('\\') + 1;

            return Normalize(reference.RelativePath).Substring(skillDirectoryLength);
        }

        private static string Normalize(string path) => path.Replace('/', '\\');
    }
}