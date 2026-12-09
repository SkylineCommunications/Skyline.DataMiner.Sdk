namespace Skyline.DataMiner.Sdk.SubTasks
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading.Tasks;
    using System.Xml.Linq;

    using Skyline.AppInstaller;
    using Skyline.DataMiner.CICD.Assemblers.Automation;
    using Skyline.DataMiner.CICD.Assemblers.Common;
    using Skyline.DataMiner.CICD.Assemblers.Common.VisualStudio.Projects;
    using Skyline.DataMiner.CICD.FileSystem;
    using Skyline.DataMiner.CICD.Loggers;
    using Skyline.DataMiner.CICD.Parsers.Automation.Xml;
    using Skyline.DataMiner.Sdk.Helpers;

    using PackageCreationData = Skyline.DataMiner.Sdk.Tasks.DmappCreation.PackageCreationData;

    internal static partial class AutomationScriptStyle
    {
        public static async Task<AppPackageScript> TryCreatingInstallScript(PackageCreationData data, ILogCollector logger)
        {
            logger.ReportDebug("Try creating install script");

            try
            {
                BuildScriptResult buildScriptResult = await BuildScript(data, logger);
                BuildResultItems buildResultItems = buildScriptResult.BuildResultItems;

                string filePath = ConvertToInstallScript(data, buildResultItems);

                List<string> assemblies = new List<string>();

                IEnumerable<string> nugetAssemblies = buildResultItems.Assemblies.Select(reference => reference.AssemblyPath);
                IEnumerable<(string assemblyFilePath, string destinationFolderPath)> extractAssemblies = AppPackageAutomationScriptBuilderHelper.ExtractAssembliesFromScript(buildResultItems.Document, nugetAssemblies);
                assemblies.AddRange(extractAssemblies.Select(reference => reference.assemblyFilePath));

                assemblies.AddRange(buildResultItems.DllAssemblies.Select(reference => reference.AssemblyPath));

                return new AppPackageScript(filePath, assemblies);
            }
            catch (Exception e)
            {
                logger.ReportError($"Unexpected exception during package creation for '{data.Project.ProjectName}': {e}");
                return null;
            }
        }

        public static async Task<IAppPackageAutomationScript> TryBuildingAutomationScript(PackageCreationData data, ILogCollector logger)
        {
            AutomationScriptBuildResult buildResult = await TryBuildingAutomationScriptWithParsedScript(data, logger);
            return buildResult?.AutomationScript;
        }

        internal static async Task<AutomationScriptBuildResult> TryBuildingAutomationScriptWithParsedScript(PackageCreationData data, ILogCollector logger)
        {
            if (String.IsNullOrEmpty(data.DataMinerSolutionId))
            {
                logger.ReportDebug("Try building automation script");
            }
            else
            {
                logger.ReportDebug("Try building solution automation script");
            }

            try
            {
                BuildScriptResult buildScriptResult = await BuildScript(data, logger);
                BuildResultItems buildResultItems = buildScriptResult.BuildResultItems;

                var appPackageAutomationScriptBuilder = new AppPackageAutomationScript.AppPackageAutomationScriptBuilder(data.Project.ProjectName,
                    data.Version,
                    ConvertToBytes(buildResultItems.Document));

                AddNuGetAssemblies(buildResultItems, appPackageAutomationScriptBuilder, logger);
                AddDllAssemblies(buildResultItems, appPackageAutomationScriptBuilder, logger);

                return new AutomationScriptBuildResult(
                    appPackageAutomationScriptBuilder.Build(),
                    buildScriptResult.Script);
            }
            catch (Exception e)
            {
                logger.ReportError($"Unexpected exception during package creation for '{data.Project.ProjectName}': {e}");
                return null;
            }
        }

        private static async Task<BuildScriptResult> BuildScript(PackageCreationData data, ILogCollector logger)
        {
            Script script = Script.Load(GetScriptXmlPath(data));
            var scriptProjects = new Dictionary<string, Project>
            {
                // Will always be one
                [data.Project.ProjectName] = data.Project,
            };

            List<Script> allScripts = new List<Script>();
            foreach (Project linkedProject in data.LinkedProjects)
            {
                if (!linkedProject.DataMinerProjectType.IsAutomationScriptStyle())
                {
                    continue;
                }

                if (!ProjectToItemConverter.TryConvertToScript(linkedProject, out Script linkedScript))
                {
                    continue;
                }

                allScripts.Add(linkedScript);
            }

            AutomationScriptBuilder automationScriptBuilder;

            if (String.IsNullOrEmpty(data.DataMinerSolutionId))
            {
                automationScriptBuilder = new AutomationScriptBuilder(script, scriptProjects, allScripts, logger, data.Project.ProjectDirectory);
            }
            else
            {
                automationScriptBuilder = new AutomationScriptBuilder(data.DataMinerSolutionId, script, scriptProjects, data.SolutionProjects, allScripts, logger, data.Project.ProjectDirectory);
            }

            BuildResultItems buildResultItems = await automationScriptBuilder.BuildAsync();

            return new BuildScriptResult(script, buildResultItems);
        }

        private static string GetScriptXmlPath(PackageCreationData data)
        {
            return FileSystem.Instance.Path.Combine(
                data.Project.ProjectDirectory,
                $"{data.Project.ProjectName}.xml");
        }

        private static string ConvertToInstallScript(PackageCreationData data, BuildResultItems buildResultItems)
        {
            // Create temp file, needs to be called Install.xml
            string tempDirectory = FileSystem.Instance.Path.Combine(data.TemporaryDirectory, Guid.NewGuid().ToString());
            FileSystem.Instance.Directory.CreateDirectory(tempDirectory);
            string filePath = FileSystem.Instance.Path.Combine(tempDirectory, "Install.xml");

            XDocument doc = XDocument.Parse(buildResultItems.Document);
            var ns = doc.Root.GetDefaultNamespace();

            foreach (var item in doc.Descendants(ns + "Param"))
            {
                // Remove the front part of the path as InstallScript won't look in the usual places
                item.Value = FileSystem.Instance.Path.GetFileName(item.Value);
            }

            FileSystem.Instance.File.WriteAllText(filePath, doc.ToString());
            return filePath;
        }

        private static void AddDllAssemblies(BuildResultItems buildResultItems, AppPackageAutomationScript.AppPackageAutomationScriptBuilder appPackageAutomationScriptBuilder, ILogCollector logger)
        {
            foreach (DllAssemblyReference assemblyReference in buildResultItems.DllAssemblies)
            {
                if (assemblyReference.AssemblyPath == null || AppPackage.AppPackageBuilder.IsDllToBeIgnored(assemblyReference.AssemblyPath))
                {
                    continue;
                }

                string folder = @"C:\Skyline DataMiner\ProtocolScripts\DllImport";
                if (assemblyReference.IsFilesPackage)
                {
                    folder = @"C:\Skyline DataMiner\Files";
                }

                var destinationDllPath = FileSystem.Instance.Path.Combine(folder, assemblyReference.DllImport);
                var destinationDirectory = FileSystem.Instance.Path.GetDirectoryName(destinationDllPath);

                logger.ReportDebug($"DLL Assembly: {assemblyReference.AssemblyPath} - {destinationDirectory}");
                appPackageAutomationScriptBuilder.WithAssembly(assemblyReference.AssemblyPath, destinationDirectory);
            }
        }

        private static void AddNuGetAssemblies(BuildResultItems buildResultItems, AppPackageAutomationScript.AppPackageAutomationScriptBuilder appPackageAutomationScriptBuilder, ILogCollector logger)
        {
            foreach (PackageAssemblyReference assemblyReference in buildResultItems.Assemblies)
            {
                if (assemblyReference.AssemblyPath == null)
                {
                    continue;
                }

                var destinationFolderPath = FileSystem.Instance.Path.Combine(@"C:\Skyline DataMiner\ProtocolScripts\DllImport", assemblyReference.DllImport);
                var destinationDirectory = FileSystem.Instance.Path.GetDirectoryName(destinationFolderPath);

                logger.ReportDebug($"NuGet Assembly: {assemblyReference.AssemblyPath} - {destinationDirectory}");
                appPackageAutomationScriptBuilder.WithAssembly(assemblyReference.AssemblyPath, destinationDirectory);
            }
        }

        private static byte[] ConvertToBytes(string @string)
        {
            // Convert to byte[].
            var memoryStream = new MemoryStream();
            using (var streamWriter = new StreamWriter(memoryStream, new UTF8Encoding(true)))
            {
                streamWriter.Write(@string);
            }

            byte[] content = memoryStream.ToArray();
            return content;
        }

        private sealed class BuildScriptResult
        {
            public BuildScriptResult(Script script, BuildResultItems buildResultItems)
            {
                Script = script;
                BuildResultItems = buildResultItems;
            }

            public Script Script { get; }

            public BuildResultItems BuildResultItems { get; }
        }
    }

    internal sealed class AutomationScriptBuildResult
    {
        public AutomationScriptBuildResult(IAppPackageAutomationScript automationScript, Script script)
        {
            AutomationScript = automationScript;
            Script = script;
        }

        public IAppPackageAutomationScript AutomationScript { get; }

        public Script Script { get; }
    }
}
