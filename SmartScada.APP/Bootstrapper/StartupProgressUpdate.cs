namespace SmartScada.App.Bootstrapper;

public sealed record StartupProgressUpdate(
    int StepIndex,
    string StepName,
    int Progress);
