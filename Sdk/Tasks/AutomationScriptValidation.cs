// ReSharper disable UnusedAutoPropertyAccessor.Global
// ReSharper disable UnusedType.Global
#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member

namespace Skyline.DataMiner.Sdk.Tasks
{
    using System;
    using System.Collections.Immutable;
    using System.Diagnostics;

    using Microsoft.Build.Framework;

    using Skyline.DataMiner.CICD.Assemblers.Common.VisualStudio.Projects;
    using Skyline.DataMiner.Sdk.SubTasks;

    using Task = Microsoft.Build.Utilities.Task;

    public class AutomationScriptValidation : Task, ICancelableTask
    {
        private bool cancel;

        internal ISdkLogCollector Logger;

        #region Properties set from targets file

        public string ProjectFile { get; set; }

        public string Debug { get; set; } // Purely for debugging purposes

        #endregion

        /// <summary>
        /// Cancel the ongoing task.
        /// </summary>
        public void Cancel()
        {
            cancel = true;
        }

        public override bool Execute()
        {
            Logger = new DataMinerSdkLogger(Log, Debug);

            string debugMessage = $"Properties - ProjectFile: '{ProjectFile}'";
            Logger.ReportDebug(debugMessage);

            Stopwatch timer = Stopwatch.StartNew();

            try
            {
                if (cancel)
                {
                    // Early cancel if necessary
                    return true;
                }

                DmappCreation.PackageCreationData preparedData = PrepareData();
                bool isValid = AutomationScriptStyle.ValidateAutomationScriptIntelligence(preparedData, Logger);
                return isValid && !Log.HasLoggedErrors;
            }
            catch (Exception e)
            {
                Log.LogError($"Unexpected exception occurred during Automation Script validation for '{ProjectFile}': {e}");
                return false;
            }
            finally
            {
                timer.Stop();
                Log.LogMessage(MessageImportance.High, $"Automation Script validation for '{ProjectFile}' took {timer.ElapsedMilliseconds} ms.");
            }
        }

        internal DmappCreation.PackageCreationData PrepareData()
        {
            Logger.ReportDebug("Preparing data");

            var globalProperties = BuildEngine9.GetGlobalProperties().ToImmutableDictionary();
            Project project = Project.Load(ProjectFile, globalProperties);

            return new DmappCreation.PackageCreationData
            {
                Project = project,
                GlobalProperties = globalProperties,
            };
        }
    }
}
