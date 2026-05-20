using SmartScada.Application.Interfaces.Devices;
using SmartScada.Application.Interfaces.Logs;
using SmartScada.Application.Interfaces.Runtime;
using SmartScada.Application.Interfaces.Tags;
using SmartScada.Domain.Common;
using SmartScada.Domain.Devices;
using SmartScada.Domain.Tags;
using SmartScada.Simulator.TestData;

namespace SmartScada.Simulator.PlcSimulator;

// `PlcSimulatorService` 不是“假数据类”，而是模拟 PLC 运行内存。
public sealed class PlcSimulatorService :
    IDeviceQueryService,
    ITagQueryService,
    ITagWriteService,
    IDeviceCommandService,
    ITagSubscriptionService
{
    private readonly List<Device> devices = new();
    private readonly List<Tag> tags = new();
    private readonly IRuntimeEventBus? runtimeEventBus;
    private readonly object subscriptionLock = new();
    private readonly Dictionary<string, List<Action<Tag>>> subscriptions = new(StringComparer.OrdinalIgnoreCase);

    // 构造函数
    public PlcSimulatorService(IRuntimeEventBus? runtimeEventBus = null)
    {
        this.runtimeEventBus = runtimeEventBus;
        devices.AddRange(DemoDeviceSeed.CreateDevices());
        tags.AddRange(DemoTagSeed.CreateTags());
    }





    public Task<IReadOnlyList<Device>> GetAllDevicesAsync() =>
        Task.FromResult<IReadOnlyList<Device>>(devices);

    public Task<Device?> GetDeviceAsync(DeviceId deviceId) =>
        Task.FromResult(devices.FirstOrDefault(d => d.Id.Equals(deviceId)));

    public Task<DeviceStatus> GetDeviceStatusAsync(DeviceId deviceId)
    {
        var device = devices.FirstOrDefault(d => d.Id.Equals(deviceId));
        return Task.FromResult(device?.Status ?? DeviceStatus.Offline);
    }

    public Task<IReadOnlyList<Tag>> GetAllTagsAsync() =>
        Task.FromResult<IReadOnlyList<Tag>>(tags);

    public Task<Tag?> GetTagAsync(TagId tagId) =>
        Task.FromResult(tags.FirstOrDefault(t => t.Id.Equals(tagId)));

    public Task<IReadOnlyList<Tag>> GetTagsBySourceAsync(TagSource source) =>
        Task.FromResult<IReadOnlyList<Tag>>(tags.Where(t => t.Source == source).ToArray());

    public Task<Result> WriteTagValueAsync(string tagName, object value)
    {
        var tag = tags.FirstOrDefault(t => t.Name == tagName);
        if (tag is null)
            return Task.FromResult(Result.Failure("Tag not found"));

        ScadaLogger.Debug($"PlcSimulator: 写入 Tag → {tagName} = {value}");
        UpdateTag(tag, value, TagQuality.Good);
        ApplyTagSideEffects(tagName, value);
        return Task.FromResult(Result.Success());
    }

    public Task<Result> WriteMultipleTagsAsync(Dictionary<string, object> tagValues)
    {
        foreach (var kvp in tagValues)
            WriteTagValueAsync(kvp.Key, kvp.Value);

        return Task.FromResult(Result.Success());
    }

    public Task<Result> WriteTagQualityAsync(string tagName, TagQuality quality)
    {
        var tag = tags.FirstOrDefault(t => t.Name == tagName);
        if (tag is null)
            return Task.FromResult(Result.Failure("Tag not found"));

        UpdateTag(tag, tag.CurrentValue.Value, quality);
        return Task.FromResult(Result.Success());
    }

    public Task<Result> WriteMultipleTagQualitiesAsync(
        IReadOnlyList<string> tagNames,
        TagQuality quality)
    {
        foreach (var tagName in tagNames)
            WriteTagQualityAsync(tagName, quality);

        return Task.FromResult(Result.Success());
    }

    // ========== IDeviceCommandService ==========

    public Task<Result> SendCommandAsync(DeviceId deviceId, DeviceCommand command)
    {
        var device = devices.FirstOrDefault(d => d.Id.Equals(deviceId));
        if (device is null)
            return Task.FromResult(Result.Failure("Device not found"));

        ScadaLogger.Debug($"PlcSimulator: 接收设备命令 → {device.Name} {command.CommandName}");
        switch (command.CommandName)
        {
            case "Start":
                device.UpdateStatus(DeviceStatus.Running);
                WriteDeviceTag(device.Name, "Running", true);
                WriteDeviceTag(device.Name, "Fault", false);
                break;

            case "Stop":
                device.UpdateStatus(DeviceStatus.Idle);
                WriteDeviceTag(device.Name, "Running", false);
                break;

            case "Reset":
                device.UpdateStatus(DeviceStatus.Idle);
                WriteDeviceTag(device.Name, "Fault", false);
                break;

            case "Home":
                device.UpdateStatus(DeviceStatus.Home);
                WriteDeviceTag(device.Name, "Home", true);
                break;
        }

        return Task.FromResult(Result.Success());
    }

    private void WriteDeviceTag(string deviceName, string suffix, object value)
    {
        var tag = tags.FirstOrDefault(t => t.Name == $"{deviceName}.{suffix}");
        if (tag is not null)
            UpdateTag(tag, value, TagQuality.Good);
    }

    private void ApplyTagSideEffects(string tagName, object value)
    {
        ScadaLogger.Debug($"PlcSimulator: Tag 副作用触发 → {tagName} = {value}");
        switch (tagName)
        {
            case "Machine.Running":
                var running = ReadBool(value);
                WriteDeviceTag("Conveyor01", "Running", running);
                WriteTagIfExists("Line.Speed", running ? 1.2 : 0.0);
                WriteTagIfExists("Line.Blocked", false);
                WriteTagIfExists("Line.Starved", false);
                WriteTagIfExists("Photoeye.ProductPresent", false);
                WriteTagIfExists("Vision.Trigger", false);
                WriteTagIfExists("Vision.Busy", false);
                WriteTagIfExists("Vision.Done", false);
                UpdateDeviceStatus("CONVEYOR-001", running ? DeviceStatus.Running : DeviceStatus.Idle);
                break;

            case "Conveyor01.Fault":
                var fault = ReadBool(value);
                UpdateDeviceStatus("CONVEYOR-001", fault ? DeviceStatus.Fault : DeviceStatus.Idle);
                if (fault)
                {
                    WriteDeviceTag("Conveyor01", "Running", false);
                    WriteTagIfExists("Machine.Running", false);
                    WriteTagIfExists("Line.Speed", 0.0);
                    WriteTagIfExists("Conveyor01.Speed", 0.0);
                    WriteTagIfExists("Photoeye.ProductPresent", false);
                    WriteTagIfExists("Vision.Trigger", false);
                    WriteTagIfExists("Vision.Busy", false);
                }

                break;

            case "Pressure.Value":
                WriteTagIfExists("Process.Pressure", value);
                break;

            case "Process.Pressure":
                WriteTagIfExists("Pressure.Value", value);
                break;
        }
    }

    private void WriteTagIfExists(string tagName, object value)
    {
        var tag = tags.FirstOrDefault(t => t.Name == tagName);
        if (tag is not null)
            UpdateTag(tag, value, TagQuality.Good);
    }

    private void UpdateDeviceStatus(string deviceId, DeviceStatus status)
    {
        var device = devices.FirstOrDefault(d => d.Id.Value == deviceId);
        device?.UpdateStatus(status);
    }

    private static bool ReadBool(object value)
    {
        return value switch
        {
            bool b => b,
            string s when bool.TryParse(s, out var parsed) => parsed,
            int i => i != 0,
            _ => false
        };
    }

    public Task<Result> ConnectAsync(DeviceId deviceId)
    {
        var device = devices.FirstOrDefault(d => d.Id.Equals(deviceId));
        if (device is null)
            return Task.FromResult(Result.Failure("Device not found"));

        device.UpdateConnectionStatus(DeviceConnectionStatus.Connected);
        if (device.Type == DeviceType.PLC)
        {
            device.UpdateStatus(DeviceStatus.Online);
        }

        return Task.FromResult(Result.Success());
    }

    public Task<Result> DisconnectAsync(DeviceId deviceId)
    {
        var device = devices.FirstOrDefault(d => d.Id.Equals(deviceId));
        if (device is null)
            return Task.FromResult(Result.Failure("Device not found"));

        device.UpdateConnectionStatus(DeviceConnectionStatus.Disconnected);
        if (device.Type == DeviceType.PLC)
        {
            device.UpdateStatus(DeviceStatus.Offline);
        }

        return Task.FromResult(Result.Success());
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

    private void UpdateTag(Tag tag, object? value, TagQuality quality)
    {
        var changed = !Equals(tag.CurrentValue.Value, value) || tag.Quality != quality;
        tag.UpdateValue(new TagValue(value, DateTime.UtcNow), quality);

        if (changed)
            NotifyTagChanged(tag);
    }

    private void NotifyTagChanged(Tag tag)
    {
        List<Action<Tag>> callbacks = new();

        lock (subscriptionLock)
        {
            if (subscriptions.TryGetValue(tag.Name, out var registered))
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
