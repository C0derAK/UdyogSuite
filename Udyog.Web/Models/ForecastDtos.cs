using Microsoft.ML.Data;

namespace Udyog.Models;

public class DailySalesRecord
{
    public DateTime Date { get; set; }
    [LoadColumn(0)] public float DayIndex { get; set; }
    [LoadColumn(1)] public float DayOfWeek { get; set; }
    [LoadColumn(2)] public float Month { get; set; }
    [LoadColumn(3)] public float Prev7DayAvg { get; set; }
    [LoadColumn(4)] public float TotalSales { get; set; }
}

public class SalesPrediction
{
    [ColumnName("Score")]
    public float PredictedSales { get; set; }
}

public class ForecastResultDto
{
    public DateTime Date { get; set; }
    public float PredictedAmount { get; set; }
    public string ModelUsed { get; set; } = string.Empty;
}
