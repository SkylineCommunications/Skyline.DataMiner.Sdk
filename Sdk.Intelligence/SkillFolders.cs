namespace Skyline.DataMiner.Sdk.Intelligence
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;

    using Skyline.DataMiner.CICD.FileSystem;

    /// <summary>
    /// Discovers skill folders (subfolders of <c>Skills</c> that contain a <c>SKILL.md</c>) and their reference files.
    /// </summary>
    internal static class SkillFolders
    {
        private const string SkillsDirectoryName = "Skills";
        private const string SkillFileName = "SKILL.md";

        // Non-Markdown extensions allowed for skill references, following the Microsoft Agent Framework resource defaults.
        // Scripts are intentionally not packaged.
        private static readonly HashSet<string> AllowedNonMarkdownReferenceExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".json", ".yaml", ".yml", ".csv", ".xml", ".txt",
        };

        /// <summary>
        /// Groups the specified Intelligence files into skill folders.
        /// Inside a skill folder, every Markdown file other than <c>SKILL.md</c> is a reference, unless it has front matter
        /// containing a name, in which case it is a standalone skill. Files with an allowed non-Markdown extension are read
        /// from the skill folder in <paramref name="projectDirectory"/> and are always references.
        /// When skill folders are nested, a file belongs to the nearest one.
        /// </summary>
        public static IReadOnlyCollection<SkillFolder> Load(string projectDirectory, IEnumerable<Helper.IntelligenceSourceFile> intelligenceFiles)
        {
            var files = intelligenceFiles
                .Select(file => (File: file, Path: Normalize(file.RelativePath)))
                .ToList();

            var skillFiles = files
                .Where(file => GetFileName(file.Path).Equals(SkillFileName, StringComparison.OrdinalIgnoreCase) &&
                               GetDirectory(file.Path).StartsWith(SkillsDirectoryName + @"\", StringComparison.OrdinalIgnoreCase))
                .ToDictionary(file => GetDirectory(file.Path), file => file.File, StringComparer.OrdinalIgnoreCase);

            var references = skillFiles.Keys.ToDictionary(directory => directory, _ => new List<Helper.IntelligenceSourceFile>(), StringComparer.OrdinalIgnoreCase);

            foreach (var (file, path) in files)
            {
                if (GetFileName(path).Equals(SkillFileName, StringComparison.OrdinalIgnoreCase) ||
                    !TryGetSkillDirectory(path, skillFiles, out var skillDirectory) ||
                    HasNamedFrontmatter(file.Content))
                {
                    continue;
                }

                references[skillDirectory].Add(file);
            }

            foreach (var file in LoadNonMarkdownReferences(projectDirectory, skillFiles.Keys))
            {
                if (TryGetSkillDirectory(Normalize(file.RelativePath), skillFiles, out var skillDirectory))
                {
                    references[skillDirectory].Add(file);
                }
            }

            return skillFiles
                .Select(skill => new SkillFolder(skill.Value, references[skill.Key]))
                .ToList();
        }

        private static IEnumerable<Helper.IntelligenceSourceFile> LoadNonMarkdownReferences(string projectDirectory, IEnumerable<string> skillDirectories)
        {
            // Nested skill folders are skipped here because their files are already found by the outer skill folder.
            var topLevelSkillDirectories = skillDirectories
                .Where(directory => !skillDirectories.Any(other => directory.StartsWith(other + @"\", StringComparison.OrdinalIgnoreCase)))
                .ToList();

            foreach (var skillDirectory in topLevelSkillDirectories)
            {
                var fullDirectory = Path.Combine(projectDirectory, skillDirectory.Replace('\\', Path.DirectorySeparatorChar));
                foreach (var file in FileSystem.Instance.Directory.GetFiles(fullDirectory, "*", SearchOption.AllDirectories))
                {
                    if (!AllowedNonMarkdownReferenceExtensions.Contains(Path.GetExtension(file)))
                    {
                        continue;
                    }

                    yield return new Helper.IntelligenceSourceFile
                    {
                        FullPath = file,
                        RelativePath = file.Replace(projectDirectory, "").TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                        Content = File.ReadAllText(file),
                    };
                }
            }
        }

        private static bool TryGetSkillDirectory(string path, IDictionary<string, Helper.IntelligenceSourceFile> skillFiles, out string skillDirectory)
        {
            for (var directory = GetDirectory(path); directory.Length > 0; directory = GetDirectory(directory))
            {
                if (skillFiles.ContainsKey(directory))
                {
                    skillDirectory = directory;
                    return true;
                }
            }

            skillDirectory = null;
            return false;
        }

        private static bool HasNamedFrontmatter(string content)
        {
            try
            {
                return !String.IsNullOrEmpty(FrontmatterParser.Parse<Frontmatter>(content).Name);
            }
            catch (FrontmatterParseException)
            {
                return false;
            }
        }

        private static string Normalize(string path) => path.Replace('/', '\\');

        private static string GetDirectory(string path)
        {
            var index = path.LastIndexOf('\\');
            return index < 0 ? String.Empty : path.Substring(0, index);
        }

        private static string GetFileName(string path) => path.Substring(path.LastIndexOf('\\') + 1);
    }
}