using System.Globalization;
using System.Text;
using ExcelDataReader;

namespace StardewSeedSearcher.Data
{
    internal static class SeedFileReader
    {
        private const string ExportSeedListHeading = "----------- 种子列表 -----------";
        private const string ExportFooter = "========================================";

        static SeedFileReader()
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        }

        public static int[] Read(Stream stream, string fileName, CancellationToken cancellationToken)
        {
            var seeds = new HashSet<int>();
            string extension = Path.GetExtension(fileName).ToLowerInvariant();
            switch (extension)
            {
                case ".xlsx":
                case ".xls":
                case ".xlsm":
                case ".xlsb":
                    using (var reader = ExcelReaderFactory.CreateReader(stream))
                    {
                        ReadFirstColumn(reader, seeds, cancellationToken);
                    }
                    break;
                case ".csv":
                case ".tsv":
                    using (var reader = ExcelReaderFactory.CreateCsvReader(stream, new ExcelReaderConfiguration
                    {
                        AutodetectSeparators = extension == ".tsv" ? ['\t'] : [',', ';']
                    }))
                    {
                        ReadFirstColumn(reader, seeds, cancellationToken);
                    }
                    break;
                case ".txt":
                    using (var reader = new StreamReader(stream))
                    {
                        ReadTextSeeds(reader, seeds, cancellationToken);
                    }
                    break;
                default:
                    throw new NotSupportedException("请选择 XLSX、XLS、XLSM、XLSB、CSV、TSV 或 TXT 文件。");
            }

            return seeds.ToArray();
        }

        private static void ReadTextSeeds(StreamReader reader, HashSet<int> seeds, CancellationToken cancellationToken)
        {
            bool inExportSeedList = false;
            while (reader.ReadLine() is { } line)
            {
                cancellationToken.ThrowIfCancellationRequested();
                string trimmed = line.Trim();
                if (!inExportSeedList && trimmed == ExportSeedListHeading)
                {
                    // 识别到导出文件的种子列表后，丢弃此前可能读取的数字。
                    seeds.Clear();
                    inExportSeedList = true;
                    continue;
                }

                if (inExportSeedList && trimmed == ExportFooter)
                {
                    break;
                }

                int tab = line.IndexOf('\t');
                AddSeed(seeds, tab < 0 ? line : line[..tab]);
            }
        }

        private static void ReadFirstColumn(IExcelDataReader reader, HashSet<int> seeds, CancellationToken cancellationToken)
        {
            // 读取第一张工作表的 A 列。
            while (reader.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (reader.FieldCount > 0)
                {
                    AddSeed(seeds, reader.GetValue(0));
                }
            }
        }

        private static void AddSeed(HashSet<int> seeds, object? value)
        {
            switch (value)
            {
                case int number when number > 0:
                    seeds.Add(number);
                    break;
                case double number when number is >= 1 and <= int.MaxValue && number == Math.Truncate(number):
                    seeds.Add((int)number);
                    break;
                case string text when int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int seed) && seed > 0:
                    seeds.Add(seed);
                    break;
            }
        }
    }
}
