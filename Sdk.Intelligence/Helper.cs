namespace Skyline.DataMiner.Sdk.Intelligence
{
    using System;
    using System.Collections.Generic;
    using System.IO;

    using Skyline.DataMiner.CICD.FileSystem;

    internal static class Helper
    {
        internal static IReadOnlyCollection<IntelligenceSourceFile> LoadIntelligenceFiles(string projectDirectory)
        {
            var intelligenceFiles = new List<IntelligenceSourceFile>();

            foreach (var file in FileSystem.Instance.Directory.GetFiles(projectDirectory, "*.md", SearchOption.AllDirectories))
            {
                // If it's an AboutThisFolder.md file, skip it
                if (FileSystem.Instance.Path.GetFileName(file).Equals("AboutThisFolder.md", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var relativePath = file.Replace(projectDirectory, "").TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

                intelligenceFiles.Add(new IntelligenceSourceFile
                {
                    FullPath = file,
                    RelativePath = relativePath,
                    Content = File.ReadAllText(file),
                });
            }

            return intelligenceFiles;
        }

        internal sealed class IntelligenceSourceFile
        {
            public string FullPath { get; set; }

            public string RelativePath { get; set; }

            public string Content { get; set; }
        }
    }
}