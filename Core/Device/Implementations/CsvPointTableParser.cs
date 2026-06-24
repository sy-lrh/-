using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Communication.Core.Core;
using Communication.Core.Utils;
using Microsoft.Extensions.Logging;

namespace Communication.Core.Device.Implementations
{
    public interface IPointTableParser
    {
        OperationResult<List<PLCData>> Parse(string filePath);
    }

    public class CsvPointTableParser : IPointTableParser
    {
        private readonly ILogger<CsvPointTableParser> _logger;

        public CsvPointTableParser(ILogger<CsvPointTableParser> logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public OperationResult<List<PLCData>> Parse(string filePath)
        {
            var absolutePath = Path.GetFullPath(filePath);
            if (!File.Exists(absolutePath))
            {
                return OperationResult<List<PLCData>>.Failure($"Point file not found: {absolutePath}");
            }

            try
            {
                var resultList = new List<PLCData>();
                var lines = File.ReadAllLines(absolutePath);
                for (int i = 1; i < lines.Length; i++)
                {
                    var line = lines[i];
                    if (string.IsNullOrWhiteSpace(line)) continue;

                    var parts = ParseCsvLine(line);
                    if (parts.Length >= 4)
                    {
                        var data = new PLCData
                        {
                            Module = parts[0],
                            Item = parts[1],
                            Addr = parts[2],
                            DataType = parts[3]
                        };

                        if (parts.Length >= 5 && !string.IsNullOrWhiteSpace(parts[4]))
                        {
                            if (double.TryParse(parts[4], out double scale))
                            {
                                data.Scale = scale;
                            }
                            else
                            {
                                _logger.LogWarning($"第 {i + 1} 行点位 {data.Item} ({data.Addr}) 缩放系数格式不正确: '{parts[4]}'，已使用默认值 1.0");
                            }
                        }
                        
                        if (parts.Length >= 6) data.Unit = parts[5];
                        data.AccessRights = "RW"; 
                        if (parts.Length >= 7 && !string.IsNullOrWhiteSpace(parts[6])) data.AccessRights = parts[6].Trim().ToUpper();
                        
                        resultList.Add(data);
                    }
                    else
                    {
                        _logger.LogWarning($"第 {i + 1} 行数据列数不足（期望至少4列，实际：{parts.Length}列），已跳过该行。内容: '{line}'");
                    }
                }
                return OperationResult<List<PLCData>>.Success(resultList);
            }
            catch (Exception ex)
            {
                return OperationResult<List<PLCData>>.Failure($"Failed to parse point file: {ex.Message}", ex);
            }
        }

        private string[] ParseCsvLine(string line)
        {
            var result = new List<string>();
            bool inQuotes = false;
            int startIndex = 0;

            for (int i = 0; i < line.Length; i++)
            {
                if (line[i] == '\"')
                {
                    inQuotes = !inQuotes;
                }
                else if (line[i] == ',' && !inQuotes)
                {
                    result.Add(CleanCsvField(line.Substring(startIndex, i - startIndex)));
                    startIndex = i + 1;
                }
            }
            result.Add(CleanCsvField(line.Substring(startIndex)));
            return result.ToArray();
        }

        private string CleanCsvField(string field)
        {
            field = field.Trim();
            if (field.StartsWith("\"") && field.EndsWith("\"") && field.Length >= 2)
            {
                field = field.Substring(1, field.Length - 2);
            }
            field = field.Replace("\"\"", "\"");
            return field.Trim();
        }
    }
}
