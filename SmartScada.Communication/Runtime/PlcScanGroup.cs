using System.Diagnostics;
using SmartScada.Application.Interfaces.Communication;
using SmartScada.Domain.Tags;
using SmartScada.Communication.Abstractions;
using SmartScada.Communication.Models;

namespace SmartScada.Communication.Runtime;

public sealed class PlcScanGroup
{
    private readonly IPlcDriverManager driverManager;
    private readonly PlcTagCache tagCache;
    private readonly PlcCommunicationMetrics metrics;
    private readonly PlcConnectionSupervisor? connectionSupervisor;
    private readonly ICommunicationAlarmService? communicationAlarmService;
    private readonly SemaphoreSlim scanLock = new(1, 1);

    public PlcScanGroup(
        PlcScanGroupDefinition definition,
        IPlcDriverManager driverManager,
        PlcTagCache tagCache,
        PlcCommunicationMetrics metrics,
        PlcConnectionSupervisor? connectionSupervisor = null,
        ICommunicationAlarmService? communicationAlarmService = null)
    {
        Definition = definition;
        this.driverManager = driverManager;
        this.tagCache = tagCache;
        this.metrics = metrics;
        this.connectionSupervisor = connectionSupervisor;
        this.communicationAlarmService = communicationAlarmService;
        Segments = PlcReadSegment.Create(definition.Tags);
    }

    public PlcScanGroupDefinition Definition { get; }
    public IReadOnlyList<PlcReadSegment> Segments { get; }

    public async Task ScanOnceAsync(CancellationToken cancellationToken = default)
    {
        if (!await scanLock.WaitAsync(0, cancellationToken))
            return;

        var stopwatch = Stopwatch.StartNew();

        try
        {
            var driverResult = await driverManager.GetDriverAsync(Definition.DeviceId, cancellationToken);
            if (driverResult.IsFailure || driverResult.Value is null)
            {
                MarkGroupBad(driverResult.Error ?? "PLC driver not found.");
                metrics.RecordFailure(Definition.DeviceId, Definition.Name, Definition.Tags.Count, stopwatch.Elapsed, driverResult.Error ?? "PLC driver not found.");
                await RaiseCommunicationAlarmAsync(driverResult.Error, cancellationToken);
                return;
            }

            if (connectionSupervisor is not null)
            {
                var supervisorResult = await connectionSupervisor.EnsureConnectedAsync(Definition.DeviceId, cancellationToken);
                if (supervisorResult.IsFailure)
                {
                    MarkGroupBad(supervisorResult.Error ?? "PLC connection supervisor blocked scan.");
                    metrics.RecordFailure(Definition.DeviceId, Definition.Name, Definition.Tags.Count, stopwatch.Elapsed, supervisorResult.Error ?? "PLC connection supervisor blocked scan.");
                    await RaiseCommunicationAlarmAsync(supervisorResult.Error, cancellationToken);
                    return;
                }
            }
            else if (!driverResult.Value.IsConnected)
            {
                var connectResult = await driverManager.ConnectAsync(Definition.DeviceId, cancellationToken);
                if (connectResult.IsFailure)
                {
                    MarkGroupBad(connectResult.Error ?? "PLC connection failed.");
                    metrics.RecordFailure(Definition.DeviceId, Definition.Name, Definition.Tags.Count, stopwatch.Elapsed, connectResult.Error ?? "PLC connection failed.");
                    await RaiseCommunicationAlarmAsync(connectResult.Error, cancellationToken);
                    return;
                }
            }

            var successCount = 0;

            foreach (var segment in Segments)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var results = await ReadSegmentAsync(driverResult.Value, segment, cancellationToken);

                foreach (var (definition, result) in results)
                {
                    tagCache.Update(definition, result.IsSuccess
                        ? PlcReadResult.Success(
                            result.Address,
                            PlcValueCodec.ApplyEngineeringValue(definition, result.Value),
                            result.Quality,
                            result.Timestamp)
                        : result);
                    if (result.IsSuccess)
                        successCount++;
                }
            }

            if (successCount == Definition.Tags.Count)
                metrics.RecordSuccess(Definition.DeviceId, Definition.Name, Definition.Tags.Count, stopwatch.Elapsed);
            else
            {
                metrics.RecordFailure(Definition.DeviceId, Definition.Name, Definition.Tags.Count, stopwatch.Elapsed, "One or more PLC tags failed to scan.");
                await RaiseCommunicationAlarmAsync("One or more PLC tags failed to scan.", cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            MarkGroupBad(ex.Message);
            metrics.RecordFailure(Definition.DeviceId, Definition.Name, Definition.Tags.Count, stopwatch.Elapsed, ex.Message);
            await RaiseCommunicationAlarmAsync(ex.Message, cancellationToken);
        }
        finally
        {
            scanLock.Release();
        }
    }

    private async Task<IReadOnlyList<(PlcScanTagDefinition Definition, PlcReadResult Result)>> ReadSegmentAsync(
        IPlcDriver driver,
        PlcReadSegment segment,
        CancellationToken cancellationToken)
    {
        if (driver is IPlcBatchDriver batchDriver)
        {
            var addresses = segment.Tags.Select(x => x.Address).ToArray();
            var results = await batchDriver.ReadBatchAsync(addresses, cancellationToken);
            return segment.Tags
                .Zip(results, (definition, result) => (definition, result))
                .ToArray();
        }

        var values = new List<(PlcScanTagDefinition, PlcReadResult)>();
        foreach (var definition in segment.Tags)
        {
            var result = await driver.ReadAsync(definition.Address, cancellationToken);
            values.Add((definition, result));
        }

        return values;
    }

    private void MarkGroupBad(string error)
    {
        foreach (var tag in Definition.Tags)
            tagCache.Update(tag, PlcReadResult.Failure(tag.Address, error, TagQuality.Bad));
    }

    private Task RaiseCommunicationAlarmAsync(string? error, CancellationToken cancellationToken) =>
        communicationAlarmService is null
            ? Task.CompletedTask
            : communicationAlarmService.EvaluateDeviceAsync(
                Definition.DeviceId.Value,
                metrics.GetSnapshot(Definition.DeviceId)?.FailureRate ?? 1,
                error,
                cancellationToken);
}
