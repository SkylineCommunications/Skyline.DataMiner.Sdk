namespace Skyline.DataMiner.Sdk.SubTasks
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Linq;

    using Skyline.AppInstaller;
    using Skyline.AppInstaller.Interfaces;
    using Skyline.DataMiner.CICD.FileSystem;
    using Skyline.DataMiner.CICD.Loggers;
    using Skyline.DataMiner.CICD.Parsers.Automation.Xml;
    using Skyline.DataMiner.Intelligence.Schema;
    using Skyline.DataMiner.Sdk.SubTasks.Intelligence;

    using YamlDotNet.Serialization;
    using YamlDotNet.Serialization.NamingConventions;

    using IntelligenceHelper = Skyline.DataMiner.Sdk.Intelligence.Helper;
    using PackageCreationData = Skyline.DataMiner.Sdk.Tasks.DmappCreation.PackageCreationData;

    internal static partial class AutomationScriptStyle
    {
        private static readonly IReadOnlyCollection<IAppPackageIntelligenceFile> EmptyIntelligenceBuildResult =
            new ReadOnlyCollection<IAppPackageIntelligenceFile>(new List<IAppPackageIntelligenceFile>());

        internal static IReadOnlyCollection<IAppPackageIntelligenceFile> TryBuildingAutomationScriptIntelligence(PackageCreationData data, ILogCollector logger)
        {
            if (FindIntelligenceDirectory(data.Project.ProjectDirectory) == null)
            {
                return EmptyIntelligenceBuildResult;
            }

            Script script;
            try
            {
                script = Script.Load(GetScriptXmlPath(data));
            }
            catch (Exception ex)
            {
                logger.ReportError($"Unable to load the Automation Script XML for '{data.Project.ProjectName}' while validating script tools: {ex.Message}");
                return EmptyIntelligenceBuildResult;
            }

            return TryBuildingAutomationScriptIntelligence(data, script, logger);
        }

        internal static IReadOnlyCollection<IAppPackageIntelligenceFile> TryBuildingAutomationScriptIntelligence(
            PackageCreationData data,
            Script script,
            ILogCollector logger)
        {
            string intelligenceDirectory = FindIntelligenceDirectory(data.Project.ProjectDirectory);
            if (intelligenceDirectory == null)
            {
                return EmptyIntelligenceBuildResult;
            }

            return BuildScriptTools(
                intelligenceDirectory,
                GetScriptXmlPath(data),
                script,
                logger);
        }

        private static IReadOnlyCollection<IAppPackageIntelligenceFile> BuildScriptTools(
            string intelligenceDirectory,
            string scriptXmlPath,
            Script script,
            ILogCollector logger)
        {
            if (!ScriptToolValidator.ValidateScript(script, scriptXmlPath, logger))
            {
                return EmptyIntelligenceBuildResult;
            }

            var schemaService = new ContextArtifactSchemaService();
            var yamlDeserializer = new DeserializerBuilder()
                .WithNamingConvention(CamelCaseNamingConvention.Instance)
                .IgnoreUnmatchedProperties()
                .Build();
            var buildResult = new List<IAppPackageIntelligenceFile>();
            bool isValid = true;

            foreach (IntelligenceHelper.IntelligenceSourceFile sourceFile in IntelligenceHelper.LoadIntelligenceFiles(intelligenceDirectory))
            {
                if (!ScriptToolValidator.TryValidate(
                    sourceFile,
                    script,
                    scriptXmlPath,
                    schemaService,
                    yamlDeserializer,
                    logger,
                    out ScriptToolFrontmatter frontmatter))
                {
                    isValid = false;
                    continue;
                }

                buildResult.Add(new AppPackageIntelligenceFile(frontmatter.Name, sourceFile.Content, IntelligenceFileType.ScriptTool));
            }

            return isValid
                ? new ReadOnlyCollection<IAppPackageIntelligenceFile>(buildResult)
                : EmptyIntelligenceBuildResult;
        }

        private static string FindIntelligenceDirectory(string projectDirectory)
        {
            return FileSystem.Instance.Directory
                .EnumerateDirectories(projectDirectory)
                .FirstOrDefault(directory =>
                    String.Equals(
                        FileSystem.Instance.Path.GetFileName(directory),
                        "Intelligence",
                        StringComparison.Ordinal));
        }
    }
}
