using ClosedXML.Excel;
using CsvHelper;
using Microsoft.ML;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using System.Globalization;
using Udyog.Models;

namespace Udyog.Services;

public class SalesForecastService
{
    private readonly MLContext _mlContext = new(seed: 42);

    public List<DailySalesRecord> ParseUploadedFile(IFormFile file)
    {
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        var rawRows = new List<(DateTime Date, float Sales)>();

        using var stream = file.OpenReadStream();
        if (ext == ".csv")
        {
            using var reader = new StreamReader(stream);
            using var csv = new CsvReader(reader, CultureInfo.InvariantCulture);
            rawRows = csv.GetRecords<dynamic>()
                .Select(r => (DateTime.Parse((string)r.Date), float.Parse((string)r.TotalSales)))
                .OrderBy(x => x.Item1).ToList();
        }
        else if (ext == ".xlsx")
        {
            using var workbook = new XLWorkbook(stream);
            var sheet = workbook.Worksheet(1);
            foreach (var row in sheet.RowsUsed().Skip(1))
                rawRows.Add((row.Cell(1).GetDateTime(), (float)row.Cell(2).GetDouble()));
            rawRows = rawRows.OrderBy(x => x.Date).ToList();
        }

        return BuildFeatures(rawRows);
    }

    public List<DailySalesRecord> BuildFeatures(List<(DateTime Date, float Sales)> orderedSales)
    {
        var list = new List<DailySalesRecord>();
        for (int i = 0; i < orderedSales.Count; i++)
        {
            var window = orderedSales.Skip(Math.Max(0, i - 7)).Take(Math.Min(7, i)).Select(x => x.Sales).ToList();
            float avg7 = window.Any() ? window.Average() : orderedSales[i].Sales;

            list.Add(new DailySalesRecord
            {
                Date = orderedSales[i].Date,
                DayIndex = i + 1,
                DayOfWeek = (float)orderedSales[i].Date.DayOfWeek,
                Month = orderedSales[i].Date.Month,
                Prev7DayAvg = avg7,
                TotalSales = orderedSales[i].Sales
            });
        }
        return list;
    }

    public byte[] TrainMlNetToBytes(List<DailySalesRecord> trainingData)
    {
        IDataView dataView = _mlContext.Data.LoadFromEnumerable(trainingData);
        var pipeline = _mlContext.Transforms.Concatenate("Features",
                nameof(DailySalesRecord.DayIndex),
                nameof(DailySalesRecord.DayOfWeek),
                nameof(DailySalesRecord.Month),
                nameof(DailySalesRecord.Prev7DayAvg))
            .Append(_mlContext.Regression.Trainers.FastTree(labelColumnName: nameof(DailySalesRecord.TotalSales)));

        var model = pipeline.Fit(dataView);
        using var ms = new MemoryStream();
        _mlContext.Model.Save(model, dataView.Schema, ms);
        return ms.ToArray();
    }

    public async Task<byte[]> ReadUploadedModelBytesAsync(IFormFile modelFile)
    {
        var ext = Path.GetExtension(modelFile.FileName).ToLowerInvariant();
        if (ext != ".zip" && ext != ".onnx")
            throw new InvalidOperationException("Only .onnx (Python) or .zip (ML.NET) files are supported.");

        using var ms = new MemoryStream();
        await modelFile.CopyToAsync(ms);
        return ms.ToArray();
    }

    public List<ForecastResultDto> PredictNextDaysFromBytes(
        byte[] modelBytes, string engineType, string modelDisplayName,
        List<DailySalesRecord> history, int daysAhead = 14)
    {
        var results = new List<ForecastResultDto>();
        if (!history.Any() || modelBytes.Length == 0) return results;

        var rollingSales = history.Select(h => h.TotalSales).ToList();
        var lastDate = history.Last().Date;
        int startIndex = history.Count;

        if (engineType.Equals("MLNET", StringComparison.OrdinalIgnoreCase))
        {
            using var ms = new MemoryStream(modelBytes);
            ITransformer model = _mlContext.Model.Load(ms, out _);
            var engine = _mlContext.Model.CreatePredictionEngine<DailySalesRecord, SalesPrediction>(model);

            for (int d = 1; d <= daysAhead; d++)
            {
                var targetDate = lastDate.AddDays(d);
                float avg7 = rollingSales.TakeLast(7).Average();
                var input = new DailySalesRecord
                {
                    DayIndex = startIndex + d,
                    DayOfWeek = (float)targetDate.DayOfWeek,
                    Month = targetDate.Month,
                    Prev7DayAvg = avg7
                };
                float pred = Math.Max(0, engine.Predict(input).PredictedSales);
                rollingSales.Add(pred);
                results.Add(new ForecastResultDto { Date = targetDate, PredictedAmount = pred, ModelUsed = modelDisplayName });
            }
        }
        else if (engineType.Equals("ONNX", StringComparison.OrdinalIgnoreCase))
        {
            using var session = new InferenceSession(modelBytes);
            string inputName = session.InputMetadata.Keys.First();

            for (int d = 1; d <= daysAhead; d++)
            {
                var targetDate = lastDate.AddDays(d);
                float avg7 = rollingSales.TakeLast(7).Average();
                var tensor = new DenseTensor<float>(
                    new[] { (float)(startIndex + d), (float)targetDate.DayOfWeek, targetDate.Month, avg7 },
                    new[] { 1, 4 });

                using var outputs = session.Run(new[] { NamedOnnxValue.CreateFromTensor(inputName, tensor) });
                float pred = Math.Max(0, outputs.First().AsEnumerable<float>().First());
                rollingSales.Add(pred);
                results.Add(new ForecastResultDto { Date = targetDate, PredictedAmount = pred, ModelUsed = modelDisplayName });
            }
        }

        return results;
    }
}
