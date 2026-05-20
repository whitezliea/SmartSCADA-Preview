using SmartScada.Application.Interfaces.Devices;
using SmartScada.Application.Interfaces.Runtime;
using SmartScada.Application.Interfaces.Tags;
using SmartScada.Domain.Common;
using SmartScada.Domain.Devices;
using SmartScada.Domain.Tags;
using SmartScada.Communication.Abstractions;
using SmartScada.Communication.Runtime;

namespace SmartScada.Communication.Runtime;

public sealed class PlcProtocolService :
    IDeviceQueryService,
    IDeviceCommandService,
    ITagQueryService,
    ITagWriteService,
    ITagSubscriptionService
{
    private readonly PlcTagCatalog tagCatalog;
    private readonly PlcTagCache tagCache;
    private readonly IPlcDriverManager driverManager;
    private readonly IRuntimeEventBus? runtimeEventBus;
    private readonly object subscriptionLock = new();
    private readonly Dictionary<string, List<Action<Tag>>> subscriptions = new(StringComparer.OrdinalIgnoreCase);

    public PlcProtocolService()
        : this(PlcProtocolRuntimeFactory.CreateDefault())
    {
    }

    internal PlcProtocolService(PlcProtocolRuntime runtime)
        : this(runtime.Catalog, runtime.Cache, runtime.DriverManager)
    {
    }

    public PlcProtocolService(
        PlcTagCatalog tagCatalog,
        PlcTagCache tagCache,
        IPlcDriverManager driverManager,
        IRuntimeEventBus? runtimeEventBus = null)
    {
        this.tagCatalog = tagCatalog;
        this.tagCache = tagCache;
        this.driverManager = driverManager;
        this.runtimeEventBus = runtimeEventBus;
        this.tagCache.TagChanged += NotifySubscribers;
    }

    public Task<IReadOnlyList<Device>> GetAllDevicesAsync() =>
        driverManager.GetDevicesAsync();

    public Task<Device?> GetDeviceAsync(DeviceId deviceId) =>
        driverManager.GetDeviceAsync(deviceId);

    public async Task<DeviceStatus> GetDeviceStatusAsync(DeviceId deviceId)
    {
        var device = await driverManager.GetDeviceAsync(deviceId);
        return device?.Status ?? DeviceStatus.Offline;
    }

    public Task<Result> ConnectAsync(DeviceId deviceId) =>
        driverManager.ConnectAsync(deviceId);

    public Task<Result> DisconnectAsync(DeviceId deviceId) =>
        driverManager.DisconnectAsync(deviceId);

    public Task<Result> SendCommandAsync(DeviceId deviceId, DeviceCommand command)
    {
        var tagName = command.CommandName switch
        {
            "Start" => "Machine.StartCommand",
            "Stop" => "Machine.StopCommand",
            "Reset" => "Machine.ResetCommand",
            _ => null
        };

        return tagName is null
            ? Task.FromResult(Result.Failure($"Unsupported PLC command '{command.CommandName}'."))
            : WriteTagValueAsync(tagName, command.Parameter is null ? true : command.Parameter);
    }

    public Task<IReadOnlyList<Tag>> GetAllTagsAsync() =>
        Task.FromResult(tagCache.GetAll());

    public Task<Tag?> GetTagAsync(TagId tagId) =>
        Task.FromResult(tagCache.GetById(tagId));

    public Task<IReadOnlyList<Tag>> GetTagsBySourceAsync(TagSource source) =>
        Task.FromResult(tagCache.GetBySource(source));

    public async Task<Result> WriteTagValueAsync(string tagName, object value)
    {
        var definitionResult = tagCatalog.GetByName(tagName);
        if (definitionResult.IsFailure || definitionResult.Value is null)
            return Result.Failure(definitionResult.Error ?? $"PLC tag '{tagName}' is not configured.");

        var writeResult = await driverManager.WriteAsync(
            definitionResult.Value,
            PlcValueCodec.ConvertForWrite(definitionResult.Value, value));
        tagCache.Update(definitionResult.Value, writeResult);

        return writeResult.IsSuccess
            ? Result.Success()
            : Result.Failure(writeResult.Error ?? $"Failed to write PLC tag '{tagName}'.");
    }

    public async Task<Result> WriteMultipleTagsAsync(Dictionary<string, object> tagValues)
    {
        foreach (var item in tagValues)
        {
            var result = await WriteTagValueAsync(item.Key, item.Value);
            if (result.IsFailure)
                return result;
        }

        return Result.Success();
    }

    public Task SubscribeAsync(IReadOnlyList<string> tagNames, Action<Tag> onValueChanged)
    {
        lock (subscriptionLock)
        {
            foreach (var tagName in tagNames)
            {
                if (!subscriptions.TryGetValue(tagName, out var callbacks))
                {
                    callbacks = new List<Action<Tag>>();
                    subscriptions[tagName] = callbacks;
                }

                callbacks.Add(onValueChanged);
            }
        }

        return Task.CompletedTask;
    }

    public Task UnsubscribeAsync(IReadOnlyList<string> tagNames)
    {
        lock (subscriptionLock)
        {
            foreach (var tagName in tagNames)
                subscriptions.Remove(tagName);
        }

        return Task.CompletedTask;
    }

    public Task UnsubscribeAllAsync()
    {
        lock (subscriptionLock)
            subscriptions.Clear();

        return Task.CompletedTask;
    }

    private void NotifySubscribers(Tag tag)
    {
        List<Action<Tag>> callbacks;

        lock (subscriptionLock)
        {
            if (!subscriptions.TryGetValue(tag.Name, out var registered))
                return;

            callbacks = registered.ToList();
        }

        foreach (var callback in callbacks)
            callback(tag);

        if (runtimeEventBus is not null)
        {
            _ = runtimeEventBus.PublishAsync(
                new TagValueChangedEvent(
                    tag.Name,
                    tag.CurrentValue.Value,
                    tag.Quality,
                    tag.CurrentValue.Timestamp));
        }
    }
}
