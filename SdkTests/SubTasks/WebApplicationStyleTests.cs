namespace SdkTests.SubTasks
{
    using System.IO.Compression;

    using FluentAssertions;

    using Microsoft.Build.Evaluation;

    using Skyline.DataMiner.CICD.FileSystem;
    using Skyline.DataMiner.Sdk;
    using Skyline.DataMiner.Sdk.SubTasks;

    [TestClass]
    public class WebApplicationStyleTests
    {
        private string tempDirectory = null!;

        [TestInitialize]
        public void Startup()
        {
            tempDirectory = FileSystem.Instance.Directory.CreateTemporaryDirectory();
            ProjectCollection.GlobalProjectCollection.UnloadAllProjects();
        }

        [TestCleanup]
        public void Cleanup()
        {
            FileSystem.Instance.Directory.DeleteDirectory(tempDirectory);
        }

        private string WriteProject(string fileName, string propertyGroupContent)
        {
            string projectPath = FileSystem.Instance.Path.Combine(tempDirectory, fileName);
            FileSystem.Instance.File.WriteAllText(projectPath, $"""
                                                                <Project Sdk="Microsoft.NET.Sdk">
                                                                  <PropertyGroup>
                                                                    <TargetFramework>netstandard2.0</TargetFramework>
                                                                    {propertyGroupContent}
                                                                  </PropertyGroup>
                                                                </Project>
                                                                """);
            return projectPath;
        }

        [TestMethod]
        public void WebApplicationStyle_GetOutputDirectory_RelativeBuildOutputFolder_ResolvesAgainstProjectDirectory()
        {
            // Arrange
            string projectPath = WriteProject("MyWebApp.csproj", "<BuildOutputFolder>build/$(Configuration)</BuildOutputFolder>");

            // Act
            string result = WebApplicationStyle.GetOutputDirectory(projectPath, new Dictionary<string, string> { { "Configuration", "Release" } });

            // Assert
            result.Should().Be(FileSystem.Instance.Path.GetFullPath(FileSystem.Instance.Path.Combine(tempDirectory, "build", "Release")));
        }

        [TestMethod]
        public void WebApplicationStyle_GetOutputDirectory_BuildOutputFolderSet_ReturnsBuildOutputFolder()
        {
            // Arrange
            string projectPath = WriteProject("MyWebApp.csproj", "<BuildOutputFolder>$(MSBuildProjectDirectory)/out</BuildOutputFolder>");

            // Act
            string result = WebApplicationStyle.GetOutputDirectory(projectPath, new Dictionary<string, string> { { "Configuration", "Debug" } });

            // Assert
            result.Should().Be(FileSystem.Instance.Path.GetFullPath(FileSystem.Instance.Path.Combine(tempDirectory, "out")));
        }

        [TestMethod]
        public void WebApplicationStyle_GetOutputDirectory_Csproj_ReturnsWwwrootInPublishDirectory()
        {
            // Arrange
            string projectPath = WriteProject("MyWebApp.csproj", String.Empty);

            // Act
            string result = WebApplicationStyle.GetOutputDirectory(projectPath, new Dictionary<string, string> { { "Configuration", "Release" } });

            // Assert
            result.Should().Be(FileSystem.Instance.Path.GetFullPath(FileSystem.Instance.Path.Combine(tempDirectory, "bin", "Release", "netstandard2.0", "publish", "wwwroot")));
        }

        [TestMethod]
        [DataRow("web.config")]
        [DataRow("Web.Custom.config")]
        [DataRow(".htaccess")]
        [DataRow("server.ini")]
        [DataRow("README")]
        public void WebApplicationStyle_ValidateAssetFiles_DisallowedFile_ReturnsError(string fileName)
        {
            // Arrange
            string outputDirectory = FileSystem.Instance.Path.Combine(tempDirectory, "dist");
            FileSystem.Instance.Directory.CreateDirectory(outputDirectory);
            string disallowedFilePath = FileSystem.Instance.Path.Combine(outputDirectory, fileName);
            FileSystem.Instance.File.WriteAllText(disallowedFilePath, "disallowed");
            ISdkLogCollector logger = new TestLogCollector(false);

            // Act
            bool result = WebApplicationStyle.ValidateAssetFiles(outputDirectory, "MyWebApp", logger);

            // Assert
            result.Should().BeFalse();
            logger.Logging.Should().ContainMatch($"ERROR: *asset file '{fileName}' with disallowed extension *");
            logger.Logging.Should().ContainMatch("ERROR: *Allowed extensions: *.html*");
            logger.Logging.Should().ContainMatch("ERROR: *Allowed extensions: *.webmanifest*");
            logger.Logging.Should().ContainMatch("ERROR: *Allowed extensions: *.gz*");
        }

        [TestMethod]
        [DataRow("index.html")]
        [DataRow("index.htm")]
        [DataRow("styles.css")]
        [DataRow("app.js")]
        [DataRow("worker.mjs")]
        [DataRow("manifest.webmanifest")]
        [DataRow("font.woff2")]
        [DataRow("module.wasm")]
        [DataRow("logo.png")]
        [DataRow("photo.jpg")]
        [DataRow("photo.jpeg")]
        [DataRow("animation.gif")]
        [DataRow("image.webp")]
        [DataRow("image.avif")]
        [DataRow("icon.svg")]
        [DataRow("favicon.ico")]
        [DataRow("data.json")]
        [DataRow("app-settings.json")]
        [DataRow("feed.xml")]
        [DataRow("notes.txt")]
        [DataRow("data.csv")]
        [DataRow("document.pdf")]
        [DataRow("audio.mp3")]
        [DataRow("audio.wav")]
        [DataRow("audio.ogg")]
        [DataRow("audio.oga")]
        [DataRow("audio.opus")]
        [DataRow("audio.m4a")]
        [DataRow("audio.aac")]
        [DataRow("audio.flac")]
        [DataRow("video.mp4")]
        [DataRow("video.webm")]
        [DataRow("video.ogv")]
        [DataRow("video.mov")]
        [DataRow("video.m4v")]
        [DataRow("asset.br")]
        [DataRow("asset.gz")]
        public void WebApplicationStyle_ValidateAssetFiles_AllowedFile_ReturnsSuccess(string fileName)
        {
            string outputDirectory = FileSystem.Instance.Path.Combine(tempDirectory, "dist");
            FileSystem.Instance.Directory.CreateDirectory(outputDirectory);
            FileSystem.Instance.File.WriteAllText(FileSystem.Instance.Path.Combine(outputDirectory, fileName), "{}");
            ISdkLogCollector logger = new TestLogCollector(false);

            bool result = WebApplicationStyle.ValidateAssetFiles(outputDirectory, "MyWebApp", logger);

            result.Should().BeTrue();
            logger.Logging.Should().NotContainMatch("ERROR:*");
        }

        [TestMethod]
        public void WebApplicationStyle_ValidateAssetFiles_OutputExceeds250MB_ReturnsError()
        {
            string outputDirectory = FileSystem.Instance.Path.Combine(tempDirectory, "dist");
            FileSystem.Instance.Directory.CreateDirectory(outputDirectory);
            string assetPath = FileSystem.Instance.Path.Combine(outputDirectory, "large.js");

            using (Stream stream = FileSystem.Instance.File.Open(assetPath, FileMode.Create, FileAccess.Write))
            {
                stream.SetLength((250L * 1024 * 1024) + 1);
            }

            ISdkLogCollector logger = new TestLogCollector(false);

            bool result = WebApplicationStyle.ValidateAssetFiles(outputDirectory, "MyWebApp", logger);

            result.Should().BeFalse();
            logger.Logging.Should().ContainMatch("ERROR: *exceeds the maximum unzipped size of 250 MB.*");
        }

        [TestMethod]
        public void WebApplicationStyle_ValidateZipFileSize_ZipExceeds50MB_ReturnsError()
        {
            string zipFilePath = FileSystem.Instance.Path.Combine(tempDirectory, "MyWebApp.zip");
            using (Stream stream = FileSystem.Instance.File.Open(zipFilePath, FileMode.Create, FileAccess.Write))
            {
                stream.SetLength((50L * 1024 * 1024) + 1);
            }

            ISdkLogCollector logger = new TestLogCollector(false);

            bool result = WebApplicationStyle.ValidateZipFileSize(zipFilePath, "MyWebApp", logger);

            result.Should().BeFalse();
            logger.Logging.Should().ContainMatch("ERROR: *exceeds the maximum ZIP size of 50 MB.*");
        }

        [TestMethod]
        public void WebApplicationStyle_CreateZip_CreatesContentZipWithExportLayout()
        {
            // Arrange
            string outputDirectory = FileSystem.Instance.Path.Combine(tempDirectory, "dist");
            FileSystem.Instance.Directory.CreateDirectory(FileSystem.Instance.Path.Combine(outputDirectory, "assets"));
            FileSystem.Instance.File.WriteAllText(FileSystem.Instance.Path.Combine(outputDirectory, "index.html"), "<html></html>");
            FileSystem.Instance.File.WriteAllText(FileSystem.Instance.Path.Combine(outputDirectory, "assets", "app.js"), "// app");
            FileSystem.Instance.File.WriteAllText(FileSystem.Instance.Path.Combine(outputDirectory, "App.info.json"), "{ \"outdated\": true }");

            string manifestFilePath = FileSystem.Instance.Path.Combine(tempDirectory, "App.info.json");
            FileSystem.Instance.File.WriteAllText(manifestFilePath, "{ \"ID\": \"554e0e42-d497-49e9-b3c6-c00ea662b917\" }");

            string zipFilePath = FileSystem.Instance.Path.Combine(tempDirectory, "MyWebApp.zip");
            var applicationId = Guid.Parse("554E0E42-D497-49E9-B3C6-C00EA662B917");

            // Act
            WebApplicationStyle.CreateZip(outputDirectory, manifestFilePath, applicationId, zipFilePath);

            // Assert
            using ZipArchive zip = ZipFile.OpenRead(zipFilePath);
            zip.Entries.Select(entry => entry.FullName).Should().BeEquivalentTo("content.zip");

            using ZipArchive content = new ZipArchive(zip.GetEntry("content.zip")!.Open());
            content.Entries.Select(entry => entry.FullName).Should().BeEquivalentTo(
                "version.json",
                "Apps/554e0e42-d497-49e9-b3c6-c00ea662b917/index.html",
                "Apps/554e0e42-d497-49e9-b3c6-c00ea662b917/assets/app.js",
                "Apps/554e0e42-d497-49e9-b3c6-c00ea662b917/App.info.json");

            using (StreamReader reader = new StreamReader(content.GetEntry("Apps/554e0e42-d497-49e9-b3c6-c00ea662b917/App.info.json")!.Open()))
            {
                reader.ReadToEnd().Should().Contain("554e0e42-d497-49e9-b3c6-c00ea662b917", "the manifest of the project should be used");
            }

            using (StreamReader reader = new StreamReader(content.GetEntry("version.json")!.Open()))
            {
                reader.ReadToEnd().Should().Be("{ \"version\": 1 }");
            }
        }
    }
}
