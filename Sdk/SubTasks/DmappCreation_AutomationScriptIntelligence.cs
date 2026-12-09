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

        internal static bool ValidateAutomationScriptIntelligence(PackageCreationData data, ILogCollector logger)
        {
            string intelligenceDirectory = FindIntelligenceDirectory(data.Project.ProjectDirectory);
            if (intelligenceDirectory == null)
            {
                return true;
            }

            Script script;
            try
            {
                script = Script.Load(GetScriptXmlPath(data));
            }
            catch (Exception ex)
            {
                logger.ReportError($"Unable to load the Automation Script XML for '{data.Project.ProjectName}' while validating script tools: {ex.Message}");
                return false;
            }

            return ValidateScriptTools(
                intelligenceDirectory,
                GetScriptXmlPath(data),
                script,
                logger);
        }

        internal static IReadOnlyCollection<IAppPackageIntelligenceFile> BuildAutomationScriptIntelligence(PackageCreationData data)
        {
            string intelligenceDirectory = FindIntelligenceDirectory(data.Project.ProjectDirectory);
            if (intelligenceDirectory == null)
            {
                return EmptyIntelligenceBuildResult;
            }

            var yamlDeserializer = new DeserializerBuilder()
                .WithNamingConvention(CamelCaseNamingConvention.Instance)
                .IgnoreUnmatchedProperties()
                .Build();

            var buildResult = new List<IAppPackageIntelligenceFile>();
            foreach (IntelligenceHelper.IntelligenceSourceFile sourceFile in IntelligenceHelper.LoadIntelligenceFiles(intelligenceDirectory))
            {
                ScriptToolFrontmatter frontmatter =
                    IntelligenceStyle.ParseFrontmatter<ScriptToolFrontmatter>(yamlDeserializer, sourceFile.Content);
                buildResult.Add(new AppPackageIntelligenceFile(frontmatter.Name, sourceFile.Content, IntelligenceFileType.ScriptTool));
            }

            return new ReadOnlyCollection<IAppPackageIntelligenceFile>(buildResult);
        }

        private static bool ValidateScriptTools(
            string intelligenceDirectory,
            string scriptXmlPath,
            Script script,
            ILogCollector logger)
        {
            if (!ScriptToolValidator.ValidateScript(script, scriptXmlPath, logger))
            {
                return false;
            }

            var schemaService = new ContextArtifactSchemaService();
            var yamlDeserializer = new DeserializerBuilder()
                .WithNamingConvention(CamelCaseNamingConvention.Instance)
                .IgnoreUnmatchedProperties()
                .Build();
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
                }
            }

            return isValid;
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
