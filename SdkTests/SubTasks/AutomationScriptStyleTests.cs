namespace SdkTests.SubTasks
{
    using System.IO;
    using System.Xml.Linq;

    using FluentAssertions;

    using Microsoft.Build.Evaluation;
    using Microsoft.Build.Framework;
    using Microsoft.Build.Utilities;

    using Moq;

    using Skyline.DataMiner.CICD.FileSystem;
    using Skyline.DataMiner.Sdk;
    using Skyline.DataMiner.Sdk.Helpers;
    using Skyline.DataMiner.Sdk.SubTasks;
    using Skyline.DataMiner.Sdk.Tasks;

    [TestClass]
    public class AutomationScriptStyleTests
    {
        private Mock<IBuildEngine9> buildEngine = null!;
        private List<string> errors = null!;
        private List<string> warnings = null!;
        private List<BuildErrorEventArgs> errorEvents = null!;
        private List<BuildWarningEventArgs> warningEvents = null!;

        [TestInitialize]
        public void Startup()
        {
            buildEngine = new Mock<IBuildEngine9>();
            errors = [];
            warnings = [];
            errorEvents = [];
            warningEvents = [];
            buildEngine
                .Setup(engine => engine.LogErrorEvent(It.IsAny<BuildErrorEventArgs>()))
                .Callback<BuildErrorEventArgs>(e =>
                {
                    errors.Add(e.Message ?? String.Empty);
                    errorEvents.Add(e);
                });
            buildEngine
                .Setup(engine => engine.LogWarningEvent(It.IsAny<BuildWarningEventArgs>()))
                .Callback<BuildWarningEventArgs>(e =>
                {
                    warnings.Add(e.Message ?? String.Empty);
                    warningEvents.Add(e);
                });
            buildEngine
                .Setup(engine => engine.GetGlobalProperties())
                .Returns(new Dictionary<string, string> { { "Configuration", "Debug" } });
            ProjectCollection.GlobalProjectCollection.UnloadAllProjects();
        }

        [TestMethod]
        public void TryBuildingAutomationScriptIntelligence_ValidToolInExactIntelligenceDirectory_ReturnsTool()
        {
            string projectDirectory = CreateProjectDirectory();
            try
            {
                Directory.CreateDirectory(Path.Combine(projectDirectory, "Intelligence"));
                File.WriteAllText(
                    Path.Combine(projectDirectory, "Intelligence", "tool.md"),
                    CreateScriptTool("valid-script-tool", "My Script", "valid-argument"));
                Directory.CreateDirectory(Path.Combine(projectDirectory, "Intelligence", "Nested"));
                File.WriteAllText(
                    Path.Combine(projectDirectory, "Intelligence", "Nested", "second-tool.md"),
                    CreateScriptTool("second-script-tool", "My Script", "valid-argument"));

                var result = BuildAutomationScriptIntelligence(projectDirectory);

                result.Select(tool => tool.Identifier)
                    .Should()
                    .BeEquivalentTo("valid-script-tool", "second-script-tool");
                errors.Should().BeEmpty();
            }
            finally
            {
                Directory.Delete(projectDirectory, recursive: true);
            }
        }

        [TestMethod]
        public void TryBuildingAutomationScriptIntelligence_DirectoryNameIsNotExact_DoesNotReturnTools()
        {
            string projectDirectory = CreateProjectDirectory();
            try
            {
                Directory.CreateDirectory(Path.Combine(projectDirectory, "intelligence"));
                File.WriteAllText(
                    Path.Combine(projectDirectory, "intelligence", "tool.md"),
                    CreateScriptTool("ignored-script-tool", "My Script"));

                var result = BuildAutomationScriptIntelligence(projectDirectory);

                result.Should().BeEmpty();
                errors.Should().BeEmpty();
            }
            finally
            {
                Directory.Delete(projectDirectory, recursive: true);
            }
        }

        [TestMethod]
        public void TryBuildingAutomationScriptIntelligence_OnlyContainsAboutThisFolder_DoesNotRequireScriptValidation()
        {
            string projectDirectory = CreateProjectDirectory();
            try
            {
                string intelligenceDirectory = Path.Combine(projectDirectory, "Intelligence");
                Directory.CreateDirectory(intelligenceDirectory);
                File.WriteAllText(
                    Path.Combine(intelligenceDirectory, "AboutThisFolder.md"),
                    "# Intelligence");

                var result = BuildAutomationScriptIntelligence(projectDirectory);

                result.Should().BeEmpty();
                errors.Should().BeEmpty();
            }
            finally
            {
                Directory.Delete(projectDirectory, recursive: true);
            }
        }

        [TestMethod]
        public void TryBuildingAutomationScriptIntelligence_MismatchedScriptName_ReturnsNoToolsAndLogsError()
        {
            string projectDirectory = CreateProjectDirectory();
            try
            {
                Directory.CreateDirectory(Path.Combine(projectDirectory, "Intelligence"));
                File.WriteAllText(
                    Path.Combine(projectDirectory, "Intelligence", "tool.md"),
                    CreateScriptTool("invalid-script-tool", "Other Script", "valid-argument"));

                var result = BuildAutomationScriptIntelligence(projectDirectory);

                result.Should().BeEmpty();
                errors.Should().ContainSingle(error => error.Contains("references script 'Other Script'"));
            }
            finally
            {
                Directory.Delete(projectDirectory, recursive: true);
            }
        }

        [TestMethod]
        public void TryBuildingAutomationScriptIntelligence_UnknownInputArgument_ReturnsNoToolsAndLogsError()
        {
            string projectDirectory = CreateProjectDirectory();
            try
            {
                Directory.CreateDirectory(Path.Combine(projectDirectory, "Intelligence"));
                File.WriteAllText(
                    Path.Combine(projectDirectory, "Intelligence", "tool.md"),
                    CreateScriptTool("invalid-argument-tool", "My Script", "unknown-argument", "valid-argument"));

                var result = BuildAutomationScriptIntelligence(projectDirectory);

                result.Should().BeEmpty();
                errors.Should().ContainSingle(
                    error => error.Contains("contains input argument 'unknown-argument'"),
                    "Actual errors: {0}",
                    String.Join(" | ", errors));
                errorEvents.Should().ContainSingle().Which.LineNumber.Should().Be(6);
            }
            finally
            {
                Directory.Delete(projectDirectory, recursive: true);
            }
        }

        [TestMethod]
        public void AutomationScriptValidation_ReportsInvalidScriptTools()
        {
            string projectDirectory = CreateProjectDirectory();
            try
            {
                Directory.CreateDirectory(Path.Combine(projectDirectory, "Intelligence"));
                File.WriteAllText(
                    Path.Combine(projectDirectory, "Intelligence", "tool.md"),
                    CreateScriptTool("invalid-argument-tool", "My Script", "unknown-argument", "valid-argument"));

                var task = new AutomationScriptValidation
                {
                    ProjectFile = Path.Combine(projectDirectory, "My Script.csproj"),
                    BuildEngine = buildEngine.Object,
                };

                bool result = task.Execute();

                result.Should().BeFalse();
                errors.Should().ContainSingle(
                    error => error.Contains("contains input argument 'unknown-argument', but no Automation Script parameter has this description"),
                    "Actual errors: {0}",
                    String.Join(" | ", errors));
                errorEvents.Should().ContainSingle().Which.LineNumber.Should().Be(6);
            }
            finally
            {
                Directory.Delete(projectDirectory, recursive: true);
            }
        }

        [TestMethod]
        public void TryBuildingAutomationScriptIntelligence_MissingInputArgument_ReturnsNoToolsAndLogsError()
        {
            string projectDirectory = CreateProjectDirectory();
            try
            {
                Directory.CreateDirectory(Path.Combine(projectDirectory, "Intelligence"));
                File.WriteAllText(
                    Path.Combine(projectDirectory, "Intelligence", "tool.md"),
                    CreateScriptTool("missing-argument-tool", "My Script"));

                var result = BuildAutomationScriptIntelligence(projectDirectory);

                result.Should().BeEmpty();
                errors.Should().ContainSingle(
                    error => error.Contains("does not provide an input argument matching Automation Script parameter description 'valid-argument'"),
                    "Actual errors: {0}",
                    String.Join(" | ", errors));
                errorEvents.Should().ContainSingle().Which.LineNumber.Should().Be(5);
            }
            finally
            {
                Directory.Delete(projectDirectory, recursive: true);
            }
        }

        [TestMethod]
        public void TryBuildingAutomationScriptIntelligence_DuplicateInputArgument_ReturnsToolAndLogsWarning()
        {
            string projectDirectory = CreateProjectDirectory();
            try
            {
                Directory.CreateDirectory(Path.Combine(projectDirectory, "Intelligence"));
                File.WriteAllText(
                    Path.Combine(projectDirectory, "Intelligence", "tool.md"),
                    CreateScriptTool("duplicate-argument-tool", "My Script", "valid-argument", "valid-argument"));

                var result = BuildAutomationScriptIntelligence(projectDirectory);

                result.Should().ContainSingle(tool => tool.Identifier == "duplicate-argument-tool");
                errors.Should().BeEmpty();
                warnings.Should().ContainSingle(
                    warning => warning.Contains("contains duplicate input argument 'valid-argument'"),
                    "Actual warnings: {0}",
                    String.Join(" | ", warnings));
                warningEvents.Should().ContainSingle().Which.LineNumber.Should().Be(7);
            }
            finally
            {
                Directory.Delete(projectDirectory, recursive: true);
            }
        }

        [TestMethod]
        public void TryBuildingAutomationScriptIntelligence_AlwaysInteractiveScript_ReturnsNoToolsAndLogsError()
        {
            string projectDirectory = CreateProjectDirectory("Always");
            try
            {
                Directory.CreateDirectory(Path.Combine(projectDirectory, "Intelligence"));
                File.WriteAllText(
                    Path.Combine(projectDirectory, "Intelligence", "tool.md"),
                    CreateScriptTool("interactive-tool", "My Script", "valid-argument"));

                var result = BuildAutomationScriptIntelligence(projectDirectory);

                result.Should().BeEmpty();
                errors.Should().ContainSingle(error => error.Contains("uses interactivity 'Always'"));
                errorEvents.Should().ContainSingle().Which.LineNumber.Should().BeGreaterThan(0);
            }
            finally
            {
                Directory.Delete(projectDirectory, recursive: true);
            }
        }

        [TestMethod]
        public void TryBuildingAutomationScriptIntelligence_ScriptWithDummyProtocols_ReturnsNoToolsAndLogsError()
        {
            string projectDirectory = CreateProjectDirectory();
            try
            {
                AddScriptProtocol(projectDirectory);
                Directory.CreateDirectory(Path.Combine(projectDirectory, "Intelligence"));
                File.WriteAllText(
                    Path.Combine(projectDirectory, "Intelligence", "tool.md"),
                    CreateScriptTool("dummy-tool", "My Script", "valid-argument"));

                var result = BuildAutomationScriptIntelligence(projectDirectory);

                result.Should().BeEmpty();
                errors.Should().ContainSingle(error => error.Contains("contains dummy protocols"));
                errorEvents.Should().ContainSingle().Which.LineNumber.Should().Be(9);
            }
            finally
            {
                Directory.Delete(projectDirectory, recursive: true);
            }
        }

        [TestMethod]
        public void TryBuildingAutomationScriptIntelligence_ScriptWithMemoryFiles_ReturnsNoToolsAndLogsError()
        {
            string projectDirectory = CreateProjectDirectory();
            try
            {
                AddScriptMemoryFile(projectDirectory);
                Directory.CreateDirectory(Path.Combine(projectDirectory, "Intelligence"));
                File.WriteAllText(
                    Path.Combine(projectDirectory, "Intelligence", "tool.md"),
                    CreateScriptTool("memory-tool", "My Script", "valid-argument"));

                var result = BuildAutomationScriptIntelligence(projectDirectory);

                result.Should().BeEmpty();
                errors.Should().ContainSingle(error => error.Contains("contains memory files"));
                errorEvents.Should().ContainSingle().Which.LineNumber.Should().Be(10);
            }
            finally
            {
                Directory.Delete(projectDirectory, recursive: true);
            }
        }

        private IReadOnlyCollection<Skyline.AppInstaller.Interfaces.IAppPackageIntelligenceFile> BuildAutomationScriptIntelligence(string projectDirectory)
        {
            var logCollector = new DataMinerSdkLogger(new TaskLoggingHelper(buildEngine.Object, "Unit Test"), "false");
            var project = Skyline.DataMiner.CICD.Assemblers.Common.VisualStudio.Projects.Project.Load(
                Path.Combine(projectDirectory, "My Script.csproj"));
            var data = new DmappCreation.PackageCreationData
            {
                Project = project,
            };

            if (!AutomationScriptStyle.ValidateAutomationScriptIntelligence(data, logCollector))
            {
                return Array.Empty<Skyline.AppInstaller.Interfaces.IAppPackageIntelligenceFile>();
            }

            return AutomationScriptStyle.BuildAutomationScriptIntelligence(data);
        }

        private static string CreateProjectDirectory(string? interactivity = null)
        {
            string projectDirectory = Path.Combine(TestHelper.GetTestFilesDirectory(), Path.GetRandomFileName());
            Directory.CreateDirectory(projectDirectory);

            string sourceDirectory = Path.Combine(TestHelper.GetTestFilesDirectory(), "Package 3", "My Script");
            CopyDirectory(sourceDirectory, projectDirectory);

            string scriptXmlPath = Path.Combine(projectDirectory, "My Script.xml");
            XDocument scriptDocument = XDocument.Load(scriptXmlPath);
            XNamespace automationNamespace = "http://www.skyline.be/automation";
            scriptDocument
                .Descendants(automationNamespace + "Parameters")
                .Single()
                .Add(
                    new XElement(
                        automationNamespace + "ScriptParameter",
                        new XAttribute("id", "123"),
                        new XElement(automationNamespace + "Description", "valid-argument")));
            if (interactivity != null)
            {
                scriptDocument.Root!.Add(new XElement(automationNamespace + "Interactivity", interactivity));
            }

            scriptDocument.Save(scriptXmlPath);

            return projectDirectory;
        }

        private static void AddScriptProtocol(string projectDirectory)
        {
            string scriptXmlPath = Path.Combine(projectDirectory, "My Script.xml");
            XDocument scriptDocument = XDocument.Load(scriptXmlPath);
            XNamespace automationNamespace = "http://www.skyline.be/automation";
            scriptDocument
                .Descendants(automationNamespace + "Protocols")
                .Single()
                .Add(
                    new XElement(
                        automationNamespace + "Protocol",
                        new XAttribute("id", "1"),
                        new XElement(automationNamespace + "Description", "Dummy protocol"),
                        new XElement(automationNamespace + "Name", "Dummy"),
                        new XElement(automationNamespace + "Version", "1.0"),
                        new XElement(automationNamespace + "DefaultElement", "Dummy")));
            scriptDocument.Save(scriptXmlPath);
        }

        private static void AddScriptMemoryFile(string projectDirectory)
        {
            string scriptXmlPath = Path.Combine(projectDirectory, "My Script.xml");
            XDocument scriptDocument = XDocument.Load(scriptXmlPath);
            XNamespace automationNamespace = "http://www.skyline.be/automation";
            scriptDocument
                .Descendants(automationNamespace + "Memory")
                .Single()
                .Add(
                    new XElement(
                        automationNamespace + "File",
                        new XAttribute("id", "1"),
                        new XAttribute("volatile", "false"),
                        new XElement(automationNamespace + "Description", "Memory file")));
            scriptDocument.Save(scriptXmlPath);
        }

        private static string CreateScriptTool(string name, string scriptName, params string[] inputArguments)
        {
            string inputArgumentsYaml = inputArguments.Length == 0
                ? String.Empty
                : String.Concat(
                    Environment.NewLine,
                    String.Join(
                        Environment.NewLine,
                        inputArguments.Select(inputArgument => $"  - name: {inputArgument}")));

            return $"""
---
schema-version: 1.1
name: {name}
scriptName: {scriptName}
inputArguments:{inputArgumentsYaml}
---

# Script tool
""";
        }

        private static void CopyDirectory(string sourceDirectory, string destinationDirectory)
        {
            foreach (string file in Directory.GetFiles(sourceDirectory))
            {
                File.Copy(file, Path.Combine(destinationDirectory, Path.GetFileName(file)));
            }

            foreach (string directory in Directory.GetDirectories(sourceDirectory))
            {
                string destinationSubdirectory = Path.Combine(destinationDirectory, Path.GetFileName(directory));
                Directory.CreateDirectory(destinationSubdirectory);
                CopyDirectory(directory, destinationSubdirectory);
            }
        }
    }
}
