namespace Skyline.DataMiner.Sdk.SubTasks.Intelligence
{
    using System.Collections.Generic;
    using System.Linq;

    using Skyline.AppInstaller.Interfaces;
    using Skyline.DataMiner.CICD.Loggers;
    using Skyline.DataMiner.Sdk.Intelligence;

    internal static class IntelligenceNameValidator
    {
        internal static bool Validate(IEnumerable<IAppPackageIntelligenceFile> intelligenceFiles, ILogCollector logger)
        {
            var duplicateNames = intelligenceFiles
                .Where(file => file.FileType != IntelligenceFileType.SkillReference)
                .GroupBy(file => new
                {
                    Category = GetNameCategory(file.FileType),
                    Name = FrontmatterParser.Parse<Frontmatter>(file.Content).Name,
                })
                .Where(group => group.Count() > 1)
                .ToList();

            foreach (var duplicate in duplicateNames)
            {
                logger.ReportError($"Duplicate {duplicate.Key.Category} name '{duplicate.Key.Name}'.");
            }

            return duplicateNames.Count == 0;
        }

        private static string GetNameCategory(IntelligenceFileType fileType)
        {
            switch (fileType)
            {
                case IntelligenceFileType.Agent:
                    return "agent";
                case IntelligenceFileType.Skill:
                    return "skill";
                default:
                    return "tool";
            }
        }
    }
}
