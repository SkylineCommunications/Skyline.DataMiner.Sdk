namespace Skyline.DataMiner.Sdk.SubTasks.Intelligence
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    using Skyline.DataMiner.CICD.FileSystem;
    using Skyline.DataMiner.CICD.Loggers;
    using Skyline.DataMiner.CICD.Parsers.Automation.Xml;
    using Skyline.DataMiner.Intelligence.Schema;
    using Skyline.DataMiner.Sdk;

    using YamlDotNet.Serialization;

    using IntelligenceSourceFile = Skyline.DataMiner.Sdk.Intelligence.Helper.IntelligenceSourceFile;

    internal static class ScriptToolValidator
    {
        internal static bool ValidateScript(Script script, string scriptXmlPath, ILogCollector logger)
        {
            bool isValid = true;

            if (script.ScriptProtocols.Any())
            {
                ReportError(
                    logger,
                    $"Automation Script '{script.Name}' contains dummy protocols, which are not supported for Script Tools.",
                    scriptXmlPath,
                    FindXmlLineNumber(scriptXmlPath, "Protocols"));
                isValid = false;
            }

            if (script.ScriptMemoryFiles.Any())
            {
                ReportError(
                    logger,
                    $"Automation Script '{script.Name}' contains memory files, which are not supported for Script Tools.",
                    scriptXmlPath,
                    FindXmlLineNumber(scriptXmlPath, "Memory"));
                isValid = false;
            }

            if (String.Equals(
                Convert.ToString(script.Interactivity, CultureInfo.InvariantCulture),
                "Always",
                StringComparison.OrdinalIgnoreCase))
            {
                ReportError(
                    logger,
                    $"Automation Script '{script.Name}' uses interactivity 'Always', which is not supported for Script Tools.",
                    scriptXmlPath,
                    FindXmlLineNumber(scriptXmlPath, "Interactivity"));
                isValid = false;
            }

            return isValid;
        }

        internal static bool TryValidate(
            IntelligenceSourceFile sourceFile,
            Script script,
            string scriptXmlPath,
            ContextArtifactSchemaService schemaService,
            IDeserializer yamlDeserializer,
            ILogCollector logger,
            out ScriptToolFrontmatter frontmatter)
        {
            frontmatter = null;
            bool isValid = true;
            var validationResult = schemaService.Validate(sourceFile.Content, ContextArtifactType.ScriptTool);

            foreach (var error in validationResult.Errors)
            {
                string field = String.IsNullOrWhiteSpace(error.Field) ? String.Empty : $" Field: '{error.Field}'.";
                ReportError(
                    logger,
                    $"Script tool file '{sourceFile.RelativePath}' is invalid: {error.Message}{field}",
                    sourceFile.FullPath,
                    FindFrontmatterLineNumber(sourceFile.Content, error.Field));
                isValid = false;
            }

            if (!isValid)
            {
                return false;
            }

            try
            {
                frontmatter = IntelligenceStyle.ParseFrontmatter<ScriptToolFrontmatter>(yamlDeserializer, sourceFile.Content);
            }
            catch (FrontmatterParseException ex)
            {
                ReportError(
                    logger,
                    $"Error parsing script tool file '{sourceFile.RelativePath}': {ex.Message}.",
                    sourceFile.FullPath,
                    FindFrontmatterLineNumber(sourceFile.Content, null));
                return false;
            }

            return ValidateScriptTool(frontmatter, sourceFile, script, logger);
        }

        private static bool ValidateScriptTool(
            ScriptToolFrontmatter frontmatter,
            IntelligenceSourceFile sourceFile,
            Script script,
            ILogCollector logger)
        {
            bool isValid = true;
            if (!String.Equals(frontmatter.ScriptName, script.Name, StringComparison.Ordinal))
            {
                ReportError(
                    logger,
                    $"Script tool file '{sourceFile.RelativePath}' references script '{frontmatter.ScriptName}', but it belongs to '{script.Name}'.",
                    sourceFile.FullPath,
                    FindFrontmatterLineNumber(sourceFile.Content, "scriptName"));
                isValid = false;
            }

            List<ScriptToolInputArgument> inputArguments = frontmatter.InputArguments ?? new List<ScriptToolInputArgument>();
            foreach (IGrouping<string, ScriptToolInputArgument> duplicateInputArgument in inputArguments
                .GroupBy(inputArgument => inputArgument.Name, StringComparer.Ordinal)
                .Where(group => group.Count() > 1))
            {
                ReportWarning(
                    logger,
                    $"Script tool file '{sourceFile.RelativePath}' contains duplicate input argument '{duplicateInputArgument.Key}' for '{script.Name}'.",
                    sourceFile.FullPath,
                    FindFrontmatterLineNumber(sourceFile.Content, "name", duplicateInputArgument.Key, 2, true));
            }

            HashSet<string> inputArgumentNames = new HashSet<string>(
                inputArguments.Select(inputArgument => inputArgument.Name),
                StringComparer.Ordinal);
            HashSet<string> scriptParameterDescriptions = new HashSet<string>(
                script.ScriptParameters
                    .Select(parameter => parameter.Description)
                    .Where(description => !String.IsNullOrWhiteSpace(description))
                    .Select(description => description.Trim()),
                StringComparer.Ordinal);

            foreach (string inputArgumentName in inputArgumentNames)
            {
                if (!scriptParameterDescriptions.Contains(inputArgumentName))
                {
                    ReportError(
                        logger,
                        $"Script tool file '{sourceFile.RelativePath}' references unknown script parameter '{inputArgumentName}' for '{script.Name}'.",
                        sourceFile.FullPath,
                        FindFrontmatterLineNumber(sourceFile.Content, "name", inputArgumentName, 1, true));
                    isValid = false;
                }
            }

            foreach (string scriptParameterDescription in scriptParameterDescriptions)
            {
                if (!inputArgumentNames.Contains(scriptParameterDescription))
                {
                    ReportError(
                        logger,
                        $"Script tool file '{sourceFile.RelativePath}' is missing script parameter '{scriptParameterDescription}' for '{script.Name}'.",
                        sourceFile.FullPath,
                        FindFrontmatterLineNumber(sourceFile.Content, "inputArguments"));
                    isValid = false;
                }
            }

            return isValid;
        }

        private static void ReportError(ILogCollector logger, string message, string filePath, int lineNumber)
        {
            if (logger is ISdkLogCollector sdkLogger)
            {
                sdkLogger.ReportErrorForFile(message, filePath, lineNumber);
            }
            else
            {
                logger.ReportError(message);
            }
        }

        private static void ReportWarning(ILogCollector logger, string message, string filePath, int lineNumber)
        {
            if (logger is ISdkLogCollector sdkLogger)
            {
                sdkLogger.ReportWarningForFile(message, filePath, lineNumber);
            }
            else
            {
                logger.ReportWarning(message);
            }
        }

        private static int FindFrontmatterLineNumber(
            string content,
            string field,
            string value = null,
            int occurrence = 1,
            bool listItem = false)
        {
            string fieldName = GetFrontmatterFieldName(field);
            listItem |= field?.IndexOf("inputArguments[", StringComparison.OrdinalIgnoreCase) >= 0;
            int fieldOccurrence = GetFrontmatterFieldOccurrence(field);
            if (fieldOccurrence >= 0)
            {
                occurrence = fieldOccurrence + 1;
            }

            string[] lines = content.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);
            bool inFrontmatter = false;
            int valueOccurrence = 0;
            int matchingFieldOccurrence = 0;

            for (int i = 0; i < lines.Length; i++)
            {
                string trimmedLine = lines[i].Trim();
                if (!inFrontmatter)
                {
                    if (trimmedLine == "---")
                    {
                        inFrontmatter = true;
                    }

                    continue;
                }

                if (trimmedLine == "---")
                {
                    break;
                }

                if (String.IsNullOrEmpty(fieldName))
                {
                    return i + 1;
                }

                string fieldPrefix = $"{fieldName}:";
                bool isFieldLine = listItem
                    ? trimmedLine.StartsWith($"- {fieldPrefix}", StringComparison.Ordinal)
                    : trimmedLine.StartsWith(fieldPrefix, StringComparison.Ordinal);
                if (!isFieldLine)
                {
                    continue;
                }

                if (value == null)
                {
                    matchingFieldOccurrence++;
                    if (matchingFieldOccurrence == occurrence)
                    {
                        return i + 1;
                    }

                    continue;
                }

                string actualValue = trimmedLine.Substring(trimmedLine.IndexOf(fieldPrefix, StringComparison.Ordinal) + fieldPrefix.Length).Trim();
                if (!String.Equals(actualValue, value, StringComparison.Ordinal))
                {
                    continue;
                }

                valueOccurrence++;
                if (valueOccurrence == occurrence)
                {
                    return i + 1;
                }
            }

            return 1;
        }

        private static int GetFrontmatterFieldOccurrence(string field)
        {
            if (String.IsNullOrWhiteSpace(field))
            {
                return -1;
            }

            int openingBracket = field.IndexOf('[');
            int closingBracket = field.IndexOf(']', openingBracket + 1);
            if (openingBracket < 0 || closingBracket <= openingBracket + 1)
            {
                return -1;
            }

            return Int32.TryParse(
                field.Substring(openingBracket + 1, closingBracket - openingBracket - 1),
                out int occurrence)
                ? occurrence
                : -1;
        }

        private static string GetFrontmatterFieldName(string field)
        {
            if (String.IsNullOrWhiteSpace(field))
            {
                return null;
            }

            int separatorIndex = Math.Max(field.LastIndexOf('.'), field.LastIndexOf('/'));
            string fieldName = separatorIndex >= 0 ? field.Substring(separatorIndex + 1) : field;
            int arrayIndex = fieldName.IndexOf('[');
            return arrayIndex >= 0 ? fieldName.Substring(0, arrayIndex) : fieldName;
        }

        private static int FindXmlLineNumber(string filePath, string elementName)
        {
            string[] lines = FileSystem.Instance.File.ReadAllText(filePath)
                .Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);
            string elementStart = $"<{elementName}";

            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].IndexOf(elementStart, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return i + 1;
                }
            }

            return 1;
        }
    }
}
