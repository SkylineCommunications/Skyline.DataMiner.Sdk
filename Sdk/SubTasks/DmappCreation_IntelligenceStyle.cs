namespace Skyline.DataMiner.Sdk.SubTasks
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Linq;
    using System.Threading.Tasks;

    using Skyline.AppInstaller;
    using Skyline.AppInstaller.Interfaces;
    using Skyline.DataMiner.Sdk.Helpers;
    using Skyline.DataMiner.Sdk.Intelligence;

    using IntelligenceHelper = Skyline.DataMiner.Sdk.Intelligence.Helper;
    using PackageCreationData = Skyline.DataMiner.Sdk.Tasks.DmappCreation.PackageCreationData;

    internal static class IntelligenceStyle
    {
        public static Task<IReadOnlyCollection<IAppPackageIntelligenceFile>> TryBuildingIntelligenceProject(PackageCreationData data, ISdkLogCollector logger)
        {
            try
            {
                var buildResult = new List<IAppPackageIntelligenceFile>();
                var intelligenceFiles = IntelligenceHelper.LoadIntelligenceFiles(data.Project.ProjectDirectory);

                buildResult.AddRange(BuildAgents(intelligenceFiles, logger));
                buildResult.AddRange(BuildSkills(data.Project.ProjectDirectory, intelligenceFiles, logger));
                buildResult.AddRange(BuildDomTools(intelligenceFiles, logger));
                buildResult.AddRange(BuildDataSourceTools(intelligenceFiles, logger));
                buildResult.AddRange(BuildScriptTools(intelligenceFiles, logger));

                return Task.FromResult<IReadOnlyCollection<IAppPackageIntelligenceFile>>(
                    new ReadOnlyCollection<IAppPackageIntelligenceFile>(buildResult));
            }
            catch (Exception e)
            {
                logger.ReportError($"Unexpected exception during intelligence creation for '{data.Project.ProjectName}': {e}");
                return Task.FromResult<IReadOnlyCollection<IAppPackageIntelligenceFile>>(
                    new ReadOnlyCollection<IAppPackageIntelligenceFile>(
                        new List<IAppPackageIntelligenceFile>()));
            }
        }

        private static IEnumerable<IAppPackageIntelligenceFile> BuildAgents(IReadOnlyCollection<IntelligenceHelper.IntelligenceSourceFile> intelligenceFiles, ISdkLogCollector logger)
        {

            foreach (var agent in intelligenceFiles.Where(file =>
                file.RelativePath.StartsWith(@"Agents\", StringComparison.OrdinalIgnoreCase) ||
                file.RelativePath.StartsWith(@"Agents/", StringComparison.OrdinalIgnoreCase)))
            {
                AgentFrontmatter frontmatter;
                try
                {
                    frontmatter = FrontmatterParser.Parse<AgentFrontmatter>(agent.Content);
                    if (String.IsNullOrEmpty(frontmatter.Name))
                    {
                        throw new FrontmatterParseException("Agent frontmatter must contain a 'name' field.");
                    }
                }
                catch (FrontmatterParseException ex)
                {
                    logger.ReportErrorForFile($"Error parsing frontmatter for agent file '{agent.RelativePath}': {ex.Message}.", agent.FullPath);
                    continue; // Skip this agent file and continue with the next one
                }

                yield return new AppPackageIntelligenceFile(frontmatter.Id?.ToString() ?? frontmatter.Name.ToGuid().ToString(), agent.Content, IntelligenceFileType.Agent);
            }
        }

        private static IEnumerable<IAppPackageIntelligenceFile> BuildSkills(string projectDirectory, IReadOnlyCollection<IntelligenceHelper.IntelligenceSourceFile> intelligenceFiles, ISdkLogCollector logger)
        {
            var skillFolders = SkillFolders.Load(projectDirectory, intelligenceFiles).ToDictionary(folder => folder.SkillFile);
            var skillReferences = new HashSet<IntelligenceHelper.IntelligenceSourceFile>(
                skillFolders.Values.SelectMany(folder => folder.References));

            foreach (var skill in intelligenceFiles.Where(file =>
                !skillReferences.Contains(file) &&
                (file.RelativePath.StartsWith(@"Skills\", StringComparison.OrdinalIgnoreCase) ||
                 file.RelativePath.StartsWith(@"Skills/", StringComparison.OrdinalIgnoreCase))))
            {
                Frontmatter frontmatter;

                try
                {
                    frontmatter = FrontmatterParser.Parse<Frontmatter>(skill.Content);
                    if (String.IsNullOrEmpty(frontmatter.Name))
                    {
                        throw new FrontmatterParseException("Skill frontmatter must contain a 'name' field.");
                    }
                }
                catch (FrontmatterParseException ex)
                {
                    logger.ReportErrorForFile($"Error parsing frontmatter for skill file '{skill.RelativePath}': {ex.Message}.", skill.FullPath);
                    continue; // Skip this skill file and continue with the next one
                }

                yield return new AppPackageIntelligenceFile(frontmatter.Name, skill.Content, IntelligenceFileType.Skill);

                if (!skillFolders.TryGetValue(skill, out var skillFolder))
                {
                    continue;
                }

                foreach (var reference in skillFolder.References)
                {
                    // The package creator places the file at Skills\<identifier>, so the identifier keeps the file extension.
                    var identifier = $@"{frontmatter.Name}\{skillFolder.GetPathInSkillFolder(reference)}";

                    yield return new AppPackageIntelligenceFile(identifier, reference.Content, IntelligenceFileType.SkillReference);
                }
            }
        }

        private static IEnumerable<IAppPackageIntelligenceFile> BuildDomTools(IReadOnlyCollection<IntelligenceHelper.IntelligenceSourceFile> intelligenceFiles, ISdkLogCollector logger)
        {
            foreach (var dom in intelligenceFiles.Where(file =>
                file.RelativePath.StartsWith(@"Dom\", StringComparison.OrdinalIgnoreCase) ||
                file.RelativePath.StartsWith(@"Dom/", StringComparison.OrdinalIgnoreCase)))
            {
                Frontmatter frontmatter;

                try
                {
                    frontmatter = FrontmatterParser.Parse<Frontmatter>(dom.Content);
                    if (String.IsNullOrEmpty(frontmatter.Name))
                    {
                        throw new FrontmatterParseException("Dom frontmatter must contain a 'name' field.");
                    }
                }
                catch (FrontmatterParseException ex)
                {
                    logger.ReportErrorForFile($"Error parsing frontmatter for dom file '{dom.RelativePath}': {ex.Message}.", dom.FullPath);
                    continue; // Skip this dom file and continue with the next one
                }

                yield return new AppPackageIntelligenceFile(frontmatter.Name, dom.Content, IntelligenceFileType.DomTool);
            }
        }

        private static IEnumerable<IAppPackageIntelligenceFile> BuildDataSourceTools(IReadOnlyCollection<IntelligenceHelper.IntelligenceSourceFile> intelligenceFiles, ISdkLogCollector logger)
        {
            foreach (var datasource in intelligenceFiles.Where(file =>
                file.RelativePath.StartsWith(@"AdHoc\", StringComparison.OrdinalIgnoreCase) ||
                file.RelativePath.StartsWith(@"AdHoc/", StringComparison.OrdinalIgnoreCase)))
            {
                Frontmatter frontmatter;

                try
                {
                    frontmatter = FrontmatterParser.Parse<Frontmatter>(datasource.Content);
                    if (String.IsNullOrEmpty(frontmatter.Name))
                    {
                        throw new FrontmatterParseException("DataSource frontmatter must contain a 'name' field.");
                    }
                }
                catch (FrontmatterParseException ex)
                {
                    logger.ReportErrorForFile($"Error parsing frontmatter for data source file '{datasource.RelativePath}': {ex.Message}.", datasource.FullPath);
                    continue; // Skip this data source file and continue with the next one
                }

                yield return new AppPackageIntelligenceFile(frontmatter.Name, datasource.Content, IntelligenceFileType.AdhocTool);
            }
        }

        private static IEnumerable<IAppPackageIntelligenceFile> BuildScriptTools(IReadOnlyCollection<IntelligenceHelper.IntelligenceSourceFile> intelligenceFiles, ISdkLogCollector logger)
        {
            foreach (var script in intelligenceFiles.Where(file =>
                file.RelativePath.StartsWith(@"Scripts\", StringComparison.OrdinalIgnoreCase) ||
                file.RelativePath.StartsWith(@"Scripts/", StringComparison.OrdinalIgnoreCase)))
            {
                Frontmatter frontmatter;

                try
                {
                    frontmatter = FrontmatterParser.Parse<Frontmatter>(script.Content);
                    if (String.IsNullOrEmpty(frontmatter.Name))
                    {
                        throw new FrontmatterParseException("DataSource frontmatter must contain a 'name' field.");
                    }
                }
                catch (FrontmatterParseException ex)
                {
                    logger.ReportErrorForFile($"Error parsing frontmatter for script file '{script.RelativePath}': {ex.Message}.", script.FullPath);
                    continue; // Skip this script file and continue with the next one
                }

                yield return new AppPackageIntelligenceFile(frontmatter.Name, script.Content, IntelligenceFileType.ScriptTool);
            }
        }
    }
}
