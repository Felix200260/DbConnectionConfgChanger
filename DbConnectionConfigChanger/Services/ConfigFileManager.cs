using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DbConnectionConfigChanger.Services
{
    public class ConfigFileManager
    {
        private static string ReadAllTextWithEncoding(string path, out Encoding encoding)
        {
            using (var reader = new StreamReader(path, Encoding.UTF8, detectEncodingFromByteOrderMarks: true))
            {
                var content = reader.ReadToEnd();
                encoding = reader.CurrentEncoding;
                return content;
            }
        }

        public void UpdateConnectionString(string configFilePath, string newDataSource)
        {
            if (!File.Exists(configFilePath))
            {
                throw new FileNotFoundException($"Файл конфигурации не найден: {configFilePath}");
            }

            var backupPath = configFilePath + ".backup." + DateTime.Now.ToString("yyyyMMddHHmmss");
            File.Copy(configFilePath, backupPath, true);

            try
            {
                var fileContent = ReadAllTextWithEncoding(configFilePath, out var encoding);
                var lines = fileContent.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);

                bool foundExistingLine = false;
                int connectionStringsEndIndex = -1;
                var regex = new Regex(@"Data\s*Source\s*=\s*([^;"" ]+)", RegexOptions.IgnoreCase);

                for (int i = 0; i < lines.Length; i++)
                {
                    var line = lines[i].Trim();
                    var originalLine = lines[i];

                    if (line.Contains("</connectionStrings>"))
                    {
                        connectionStringsEndIndex = i;
                    }

                    var isCommented = line.StartsWith("<!--");
                    var cleanLine = isCommented ? line.Replace("<!--", "").Replace("-->", "").Trim() : line;

                    if (cleanLine.Contains("<add") && cleanLine.Contains("name=\"ModelDB\"") && cleanLine.Contains("connectionString="))
                    {
                        var dataSourceMatch = regex.Match(cleanLine);
                        if (dataSourceMatch.Success)
                        {
                            var currentDataSource = dataSourceMatch.Groups[1].Value;

                            if (currentDataSource.Equals(newDataSource, StringComparison.OrdinalIgnoreCase))
                            {
                                if (isCommented)
                                {
                                    lines[i] = originalLine.Replace("<!--", "").Replace("-->", "").Trim();
                                }
                                foundExistingLine = true;
                            }
                            else
                            {
                                if (!isCommented)
                                {
                                    var indent = originalLine.Substring(0, originalLine.Length - originalLine.TrimStart().Length);
                                    lines[i] = indent + "<!-- " + originalLine.Trim() + " -->";
                                }
                            }
                        }
                    }
                }

                if (!foundExistingLine)
                {
                    if (connectionStringsEndIndex == -1)
                    {
                        throw new Exception("Не найден тег </connectionStrings> в файле конфигурации");
                    }

                    var templateLine = "";
                    for (int i = connectionStringsEndIndex - 1; i >= 0; i--)
                    {
                        var line = lines[i].Trim();
                        if (line.StartsWith("<!--"))
                        {
                            line = line.Replace("<!--", "").Replace("-->", "").Trim();
                        }

                        if (line.Contains("<add") && line.Contains("name=\"ModelDB\""))
                        {
                            templateLine = line;
                            break;
                        }
                    }

                    if (string.IsNullOrEmpty(templateLine))
                    {
                        throw new Exception("Не найден шаблон строки подключения ModelDB");
                    }

                    var newLine = regex.Replace(templateLine, $"Data Source={newDataSource}");

                    var indent = lines[connectionStringsEndIndex - 1].Substring(0,
                        lines[connectionStringsEndIndex - 1].Length - lines[connectionStringsEndIndex - 1].TrimStart().Length);

                    var linesList = lines.ToList();
                    linesList.Insert(connectionStringsEndIndex, indent + newLine);
                    lines = linesList.ToArray();
                }

                File.WriteAllText(configFilePath, string.Join(Environment.NewLine, lines), encoding);
            }
            catch
            {
                if (File.Exists(backupPath))
                {
                    File.Copy(backupPath, configFilePath, true);
                }
                throw;
            }
        }

        public string GetCurrentDataSource(string configFilePath)
        {
            if (!File.Exists(configFilePath))
            {
                throw new FileNotFoundException($"Файл конфигурации не найден: {configFilePath}");
            }

            var fileContent = ReadAllTextWithEncoding(configFilePath, out _);
            var lines = fileContent.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);

            foreach (var lineRaw in lines)
            {
                var line = lineRaw.Trim();
                var isCommented = line.StartsWith("<!--");
                var cleanLine = isCommented ? line.Replace("<!--", "").Replace("-->", "").Trim() : line;

                if (cleanLine.Contains("<add") && cleanLine.Contains("name=\"ModelDB\"") && cleanLine.Contains("connectionString="))
                {
                    if (isCommented)
                    {
                        continue;
                    }

                    var dataSourceMatch = Regex.Match(cleanLine, @"Data\s*Source\s*=\s*([^;"" ]+)", RegexOptions.IgnoreCase);
                    if (dataSourceMatch.Success)
                    {
                        var currentDataSource = dataSourceMatch.Groups[1].Value;
                        return currentDataSource;
                    }
                }
            }

            return null;
        }
    }
}
