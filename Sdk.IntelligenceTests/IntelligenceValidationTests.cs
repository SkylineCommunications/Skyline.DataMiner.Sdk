namespace Sdk.IntelligenceTests
{
    using System.IO;

    using FluentAssertions;

    using Microsoft.Build.Framework;

    using Moq;

    using Skyline.DataMiner.Sdk.Intelligence.Tasks;

    [TestClass]
    public class IntelligenceValidationTests
    {
        [TestMethod]
        public void Execute_SkillReferenceWithoutFrontmatter_DoesNotReportErrors()
        {
            string projectDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            string skillDirectory = Path.Combine(projectDirectory, "Skills", "incident-reporting");
            Directory.CreateDirectory(Path.Combine(skillDirectory, "templates"));

            try
            {
                File.WriteAllText(
                    Path.Combine(skillDirectory, "SKILL.md"),
                    """
                    ---
                    schema-version: '2.0'
                    name: incident-reporting
                    description: Use whenever an incident needs to be reported.
                    ---
                    Use templates/incident-summary.md.
                    """);
                File.WriteAllText(Path.Combine(skillDirectory, "templates", "incident-summary.md"), "# Incident summary");

                var errors = new List<BuildErrorEventArgs>();
                var buildEngine = new Mock<IBuildEngine>();
                buildEngine
                    .Setup(engine => engine.LogErrorEvent(It.IsAny<BuildErrorEventArgs>()))
                    .Callback<BuildErrorEventArgs>(errors.Add);

                var task = new IntelligenceValidation
                {
                    ProjectDirectory = projectDirectory,
                    BuildEngine = buildEngine.Object,
                };

                task.Execute().Should().BeTrue();
                errors.Should().BeEmpty();
            }
            finally
            {
                Directory.Delete(projectDirectory, recursive: true);
            }
        }

        [TestMethod]
        public void Execute_InvalidAgent_ReportsSchemaError()
        {
            string projectDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(projectDirectory, "Agents"));

            try
            {
                File.WriteAllText(
                    Path.Combine(projectDirectory, "Agents", "agent.md"),
                    """
                    ---
                    description: An agent without a name.
                    ---
                    Agent instructions.
                    """);

                var errors = new List<BuildErrorEventArgs>();
                var buildEngine = new Mock<IBuildEngine>();
                buildEngine
                    .Setup(engine => engine.LogErrorEvent(It.IsAny<BuildErrorEventArgs>()))
                    .Callback<BuildErrorEventArgs>(errors.Add);

                var task = new IntelligenceValidation
                {
                    ProjectDirectory = projectDirectory,
                    BuildEngine = buildEngine.Object,
                };

                task.Execute().Should().BeFalse();
                errors.Should().Contain(error =>
                    error.File.EndsWith("Agents\\agent.md", StringComparison.OrdinalIgnoreCase) &&
                    error.Message != null &&
                    error.Message.Contains("Agent") &&
                    error.Message.Contains("name"));
            }
            finally
            {
                Directory.Delete(projectDirectory, recursive: true);
            }
        }
    }
}
