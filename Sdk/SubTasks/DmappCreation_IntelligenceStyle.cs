namespace Skyline.DataMiner.Sdk.SubTasks
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Linq;
    using System.Threading.Tasks;

    using Skyline.AppInstaller;
    using Skyline.AppInstaller.Interfaces;
    using Skyline.DataMiner.CICD.Loggers;
    using Skyline.DataMiner.Sdk.Helpers;
    using Skyline.DataMiner.Sdk.SubTasks.Intelligence;

    using IntelligenceHelper = Skyline.DataMiner.Sdk.Intelligence.Helper;
    using PackageCreationData = Skyline.DataMiner.Sdk.Tasks.DmappCreation.PackageCreationData;

    internal static class IntelligenceStyle
    {
        public static Task<IReadOnlyCollection<IAppPackageIntelligenceFile>> TryBuildingIntelligenceProject(PackageCreationData data, ILogCollector logger)
        {
            try
            {
                var buildResult = new List<IAppPackageIntelligenceFile>();
                var intelligenceFiles = LoadIntelligenceFiles(data);

                buildResult.AddRange(BuildAgents(intelligenceFiles, logger));
                buildResult.AddRange(BuildSkills(intelligenceFiles, logger));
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

        private static IEnumerable<IAppPackageIntelligenceFile> BuildAgents(IReadOnlyCollection<IntelligenceHelper.IntelligenceSourceFile> intelligenceFiles, ILogCollector logger)
        {

            foreach (var agent in intelligenceFiles.Where(file =>
                file.RelativePath.StartsWith(@"Agents\", StringComparison.OrdinalIgnoreCase) ||
                file.RelativePath.StartsWith(@"Agents/", StringComparison.OrdinalIgnoreCase)))
            {
                var frontmatter = new AgentFrontmatter();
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
                    logger.ReportError($"Error parsing frontmatter for agent file '{agent.RelativePath}': {ex.Message}. Full path: {agent.FullPath}");
                    continue; // Skip this agent file and continue with the next one
                }

                yield return new AppPackageIntelligenceFile(frontmatter.Id?.ToString() ?? frontmatter.Name.ToGuid().ToString(), agent.Content, IntelligenceFileType.Agent);
            }
        }

        private static IEnumerable<IAppPackageIntelligenceFile> BuildSkills(IReadOnlyCollection<IntelligenceHelper.IntelligenceSourceFile> intelligenceFiles, ILogCollector logger)
        {
            foreach (var skill in intelligenceFiles.Where(file =>
                file.RelativePath.StartsWith(@"Skills\", StringComparison.OrdinalIgnoreCase) ||
                file.RelativePath.StartsWith(@"Skills/", StringComparison.OrdinalIgnoreCase)))
            {
                var frontmatter = new Frontmatter();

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
                    logger.ReportError($"Error parsing frontmatter for agent file '{skill.RelativePath}': {ex.Message}. Full path: {skill.FullPath}");
                    continue; // Skip this agent file and continue with the next one
                }

                yield return new AppPackageIntelligenceFile(frontmatter.Name, skill.Content, IntelligenceFileType.Skill);
            }
        }

        private static IEnumerable<IAppPackageIntelligenceFile> BuildDomTools(IReadOnlyCollection<IntelligenceHelper.IntelligenceSourceFile> intelligenceFiles, ILogCollector logger)
        {
            foreach (var dom in intelligenceFiles.Where(file =>
                file.RelativePath.StartsWith(@"Dom\", StringComparison.OrdinalIgnoreCase) ||
                file.RelativePath.StartsWith(@"Dom/", StringComparison.OrdinalIgnoreCase)))
            {
                var frontmatter = new Frontmatter();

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
                    logger.ReportError($"Error parsing frontmatter for agent file '{dom.RelativePath}': {ex.Message}. Full path: {dom.FullPath}");
                    continue; // Skip this agent file and continue with the next one
                }

                yield return new AppPackageIntelligenceFile(frontmatter.Name, dom.Content, IntelligenceFileType.DomTool);
            }
        }

        private static IEnumerable<IAppPackageIntelligenceFile> BuildDataSourceTools(IReadOnlyCollection<IntelligenceHelper.IntelligenceSourceFile> intelligenceFiles, ILogCollector logger)
        {
            foreach (var datasource in intelligenceFiles.Where(file =>
                file.RelativePath.StartsWith(@"AdHoc\", StringComparison.OrdinalIgnoreCase) ||
                file.RelativePath.StartsWith(@"AdHoc/", StringComparison.OrdinalIgnoreCase)))
            {
                var frontmatter = new Frontmatter();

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
                    logger.ReportError($"Error parsing frontmatter for agent file '{datasource.RelativePath}': {ex.Message}. Full path: {datasource.FullPath}");
                    continue; // Skip this agent file and continue with the next one
                }

                yield return new AppPackageIntelligenceFile(frontmatter.Name, datasource.Content, IntelligenceFileType.AdhocTool);
            }
        }

        private static IEnumerable<IAppPackageIntelligenceFile> BuildScriptTools(IReadOnlyCollection<IntelligenceHelper.IntelligenceSourceFile> intelligenceFiles, ILogCollector logger)
        {
            foreach (var script in intelligenceFiles.Where(file =>
                file.RelativePath.StartsWith(@"Scripts\", StringComparison.OrdinalIgnoreCase) ||
                file.RelativePath.StartsWith(@"Scripts/", StringComparison.OrdinalIgnoreCase)))
            {
                var frontmatter = new Frontmatter();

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
                    logger.ReportError($"Error parsing frontmatter for agent file '{script.RelativePath}': {ex.Message}. Full path: {script.FullPath}");
                    continue; // Skip this agent file and continue with the next one
                }

                yield return new AppPackageIntelligenceFile(frontmatter.Name, script.Content, IntelligenceFileType.ScriptTool);
            }
        }

        private static IReadOnlyCollection<IntelligenceHelper.IntelligenceSourceFile> LoadIntelligenceFiles(PackageCreationData data)
        {
            return IntelligenceHelper.LoadIntelligenceFiles(data.Project.ProjectDirectory);
        }

    }
}
