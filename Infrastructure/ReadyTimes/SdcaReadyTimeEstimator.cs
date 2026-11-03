using dotnet_campus_canteen.Domain.ReadyTimes;
using Microsoft.ML;
using Microsoft.ML.Data;
using Microsoft.ML.Trainers;

namespace dotnet_campus_canteen.Infrastructure.ReadyTimes;

public class SdcaReadyTimeEstimator : IReadyTimeEstimator
{
  public const double HoldoutFraction = 0.2;
  public const double MinimumMinutes = 1.0;

  private readonly PredictionEngine<PreparationTimeSample, PreparationTimePrediction> _engine;
  private readonly object _engineLock = new();

  public ReadyTimeEvaluation Evaluation { get; }

  public SdcaReadyTimeEstimator(ILogger<SdcaReadyTimeEstimator>? logger = null)
    : this(SyntheticPreparationTimeGenerator.Generate(), logger)
  {
  }

  public SdcaReadyTimeEstimator(IReadOnlyList<PreparationTimeSample> samples, ILogger<SdcaReadyTimeEstimator>? logger = null)
  {
    var trainCount = (int)Math.Round(samples.Count * (1 - HoldoutFraction));
    if (trainCount < 2 || trainCount >= samples.Count)
    {
      throw new ArgumentException("Samples must be large enough for a train and a held-out part.", nameof(samples));
    }

    var train = samples.Take(trainCount).ToList();
    var holdout = samples.Skip(trainCount).ToList();

    var ml = new MLContext(seed: 0);
    var pipeline = ml.Transforms.Concatenate("Features",
        nameof(PreparationTimeSample.ItemCount),
        nameof(PreparationTimeSample.IngredientCount),
        nameof(PreparationTimeSample.OrdersInQueue),
        nameof(PreparationTimeSample.HourOfDay),
        nameof(PreparationTimeSample.IsRushHour))
      .Append(ml.Transforms.NormalizeMinMax("Features"))
      .Append(ml.Regression.Trainers.Sdca(new SdcaRegressionTrainer.Options
      {
        LabelColumnName = nameof(PreparationTimeSample.Label),
        FeatureColumnName = "Features",
        NumberOfThreads = 1 // single thread => deterministic training
      }));

    var model = pipeline.Fit(ml.Data.LoadFromEnumerable(train));
    _engine = ml.Model.CreatePredictionEngine<PreparationTimeSample, PreparationTimePrediction>(model);

    var predictions = model.Transform(ml.Data.LoadFromEnumerable(holdout))
      .GetColumn<float>(nameof(PreparationTimePrediction.Score))
      .ToList();

    var modelMae = holdout.Zip(predictions, (s, p) => Math.Abs(s.Label - (double)p)).Average();
    var trainAverage = train.Average(s => (double)s.Label);
    var baselineMae = holdout.Average(s => Math.Abs(s.Label - trainAverage));
    Evaluation = new ReadyTimeEvaluation(holdout.Count, modelMae, baselineMae);

    logger?.LogInformation(
      "Ready time model trained on {TrainCount} synthetic samples | Held-out MAE: {ModelMae:F2} min, baseline (global average) MAE: {BaselineMae:F2} min",
      train.Count, modelMae, baselineMae);
  }

  public ReadyTimeEstimate Estimate(ReadyTimeInput input)
  {
    var sample = new PreparationTimeSample
    {
      ItemCount = Math.Max(0, input.ItemCount),
      IngredientCount = Math.Max(0, input.IngredientCount),
      OrdersInQueue = Math.Max(0, input.OrdersInQueue),
      HourOfDay = input.HourOfDay,
      IsRushHour = SyntheticPreparationTimeGenerator.IsRushHour(input.HourOfDay) ? 1f : 0f
    };

    float score;
    lock (_engineLock) 
    {
      score = _engine.Predict(sample).Score;
    }

    var predicted = Math.Max(MinimumMinutes, float.IsFinite(score) ? score : MinimumMinutes);
    var from = Math.Max(MinimumMinutes, predicted - Evaluation.ModelMae);
    var to = predicted + Evaluation.ModelMae;
    return new ReadyTimeEstimate(Math.Round(from, 1), Math.Round(to, 1));
  }
}
