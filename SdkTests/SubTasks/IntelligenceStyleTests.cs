namespace SdkTests.SubTasks
{
    using System.IO;

    using FluentAssertions;

    using Skyline.DataMiner.CICD.Assemblers.Common.VisualStudio.Projects;
    using Skyline.DataMiner.Sdk.SubTasks;
    using Skyline.DataMiner.Sdk.SubTasks.Intelligence;
    using Skyline.DataMiner.Sdk.Tasks;

    [TestClass]
    public class IntelligenceStyleTests
    {
        [TestMethod]
        public void Validate_DuplicateToolNamesWithinType_ReturnsFalseAndLogsError()
        {
            string projectDirectory = CreateProjectDirectory();
            try
            {
                WriteIntelligenceFile(projectDirectory, "AdHoc", "first.md", "duplicate");
                WriteIntelligenceFile(projectDirectory, "AdHoc", "second.md", "duplicate");

                (IReadOnlyCollection<Skyline.AppInstaller.Interfaces.IAppPackageIntelligenceFile> result, TestLogCollector logger) =
                    BuildIntelligenceProject(projectDirectory);

                IntelligenceNameValidator.Validate(result, logger).Should().BeFalse();
                result.Should().HaveCount(2);
                logger.Logging.Should().ContainSingle(log => log.Contains("Duplicate tool name 'duplicate'."));
            }
            finally
            {
                Directory.Delete(projectDirectory, recursive: true);
            }
        }

        [TestMethod]
        public void Validate_DuplicateToolNamesAcrossTypes_ReturnsFalseAndLogsError()
        {
            string projectDirectory = CreateProjectDirectory();
            try
            {
                WriteIntelligenceFile(projectDirectory, "AdHoc", "data-source.md", "duplicate");
                WriteIntelligenceFile(projectDirectory, "Scripts", "script.md", "duplicate");

                (IReadOnlyCollection<Skyline.AppInstaller.Interfaces.IAppPackageIntelligenceFile> result, TestLogCollector logger) =
                    BuildIntelligenceProject(projectDirectory);

                IntelligenceNameValidator.Validate(result, logger).Should().BeFalse();
                result.Should().HaveCount(2);
                logger.Logging.Should().ContainSingle(log => log.Contains("Duplicate tool name 'duplicate'."));
            }
            finally
            {
                Directory.Delete(projectDirectory, recursive: true);
            }
        }

        [TestMethod]
        public void Validate_DuplicateToolNamesAcrossProjects_ReturnsFalseAndLogsError()
        {
            const string content = """
                ---
                name: duplicate
                ---
                Test intelligence file.
                """;
            var intelligenceFiles = new[]
            {
                new Skyline.AppInstaller.AppPackageIntelligenceFile(
                    "dom-tool",
                    content,
                    Skyline.AppInstaller.Interfaces.IntelligenceFileType.DomTool),
                new Skyline.AppInstaller.AppPackageIntelligenceFile(
                    "script-tool",
                    content,
                    Skyline.AppInstaller.Interfaces.IntelligenceFileType.ScriptTool),
            };
            var logger = new TestLogCollector(debugMode: false);

            IntelligenceNameValidator.Validate(intelligenceFiles, logger).Should().BeFalse();
            logger.Logging.Should().ContainSingle(log => log.Contains("Duplicate tool name 'duplicate'."));
        }

        [TestMethod]
        public void Validate_DuplicateNamesAcrossCategories_ReturnsTrue()
        {
            string projectDirectory = CreateProjectDirectory();
            try
            {
                WriteIntelligenceFile(projectDirectory, "Agents", "agent.md", "shared");
                WriteIntelligenceFile(projectDirectory, "Skills", "skill.md", "shared");
                WriteIntelligenceFile(projectDirectory, "AdHoc", "tool.md", "shared");

                (IReadOnlyCollection<Skyline.AppInstaller.Interfaces.IAppPackageIntelligenceFile> result, TestLogCollector logger) =
                BuildIntelligenceProject(projectDirectory);

                IntelligenceNameValidator.Validate(result, logger).Should().BeTrue();
                result.Should().HaveCount(3);
                logger.Logging.Should().BeEmpty();
            }
            finally
            {
                Directory.Delete(projectDirectory, recursive: true);
            }
        }

        [TestMethod]
        public void TryBuildingIntelligenceProject_SkillFolderWithReferences_PackagesSkillAndReferences()
        {
            string projectDirectory = CreateProjectDirectory();
            try
            {
                string skillDirectory = Path.Combine(projectDirectory, "Skills", "incident-reporting");
                Directory.CreateDirectory(Path.Combine(skillDirectory, "templates"));
                File.WriteAllText(
                    Path.Combine(skillDirectory, "SKILL.md"),
                    """
                    ---
                    name: incident-reporting
                    ---
                    Use additional-context.md and templates/incident-summary.md.
                    """);
                File.WriteAllText(Path.Combine(skillDirectory, "additional-context.md"), "# Context");
                File.WriteAllText(Path.Combine(skillDirectory, "templates", "incident-summary.md"), "# Summary");
                File.WriteAllText(Path.Combine(skillDirectory, "templates", "severity.json"), "{ \"levels\": [] }");
                File.WriteAllText(Path.Combine(skillDirectory, "diagram.png"), "not a supported reference");
                File.WriteAllText(Path.Combine(skillDirectory, "collect-alarms.py"), "print('scripts are not packaged')");
                WriteIntelligenceFile(projectDirectory, Path.Combine("Skills", "incident-reporting"), "standalone.md", "standalone");
                WriteIntelligenceFile(projectDirectory, "Skills", "legacy.md", "legacy");
                WriteIntelligenceFile(projectDirectory, Path.Combine("Skills", "legacy-folder"), "legacy-in-folder.md", "legacy-in-folder");

                (IReadOnlyCollection<Skyline.AppInstaller.Interfaces.IAppPackageIntelligenceFile> result, TestLogCollector logger) =
                    BuildIntelligenceProject(projectDirectory);

                logger.Logging.Should().BeEmpty();
                result.Select(file => (file.Identifier, file.FileType)).Should().BeEquivalentTo(new[]
                {
                    ("incident-reporting", Skyline.AppInstaller.Interfaces.IntelligenceFileType.Skill),
                    (@"incident-reporting\additional-context.md", Skyline.AppInstaller.Interfaces.IntelligenceFileType.SkillReference),
                    (@"incident-reporting\templates\incident-summary.md", Skyline.AppInstaller.Interfaces.IntelligenceFileType.SkillReference),
                    (@"incident-reporting\templates\severity.json", Skyline.AppInstaller.Interfaces.IntelligenceFileType.SkillReference),
                    ("standalone", Skyline.AppInstaller.Interfaces.IntelligenceFileType.Skill),
                    ("legacy", Skyline.AppInstaller.Interfaces.IntelligenceFileType.Skill),
                    ("legacy-in-folder", Skyline.AppInstaller.Interfaces.IntelligenceFileType.Skill),
                });
                result.Single(file => file.Identifier == @"incident-reporting\templates\severity.json").Content.Should().Be("{ \"levels\": [] }");
                IntelligenceNameValidator.Validate(result, logger).Should().BeTrue();
            }
            finally
            {
                Directory.Delete(projectDirectory, recursive: true);
            }
        }

        private static (IReadOnlyCollection<Skyline.AppInstaller.Interfaces.IAppPackageIntelligenceFile>, TestLogCollector) BuildIntelligenceProject(string projectDirectory)
        {
            var project = Project.Load(Path.Combine(projectDirectory, "MyPackage.csproj"));
            var data = new DmappCreation.PackageCreationData
            {
                Project = project,
            };
            var logger = new TestLogCollector(debugMode: false);
            var result = IntelligenceStyle.TryBuildingIntelligenceProject(data, logger).Result;
            return (result, logger);
        }

        private static string CreateProjectDirectory()
        {
            string projectDirectory = Path.Combine(TestHelper.GetTestFilesDirectory(), Path.GetRandomFileName());
            CopyDirectory(
                Path.Combine(TestHelper.GetTestFilesDirectory(), "Package 3", "MyPackage"),
                projectDirectory);
            return projectDirectory;
        }

        private static void WriteIntelligenceFile(string projectDirectory, string directoryName, string fileName, string name)
        {
            string directory = Path.Combine(projectDirectory, directoryName);
            Directory.CreateDirectory(directory);
            File.WriteAllText(
                Path.Combine(directory, fileName),
                $"""
                ---
                name: {name}
                ---
                Test intelligence file.
                """);
        }

        private static void CopyDirectory(string sourceDirectory, string destinationDirectory)
        {
            Directory.CreateDirectory(destinationDirectory);
            foreach (string file in Directory.GetFiles(sourceDirectory))
            {
                File.Copy(file, Path.Combine(destinationDirectory, Path.GetFileName(file)));
            }

            foreach (string directory in Directory.GetDirectories(sourceDirectory))
            {
                CopyDirectory(directory, Path.Combine(destinationDirectory, Path.GetFileName(directory)));
            }
        }
    }
}
