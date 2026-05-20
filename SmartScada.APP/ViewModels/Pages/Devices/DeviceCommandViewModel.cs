using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SmartScada.App.ViewModels.Base;
using SmartScada.Application.Interfaces.Devices;
using SmartScada.Application.Interfaces.Logs;
using SmartScada.Domain.Devices;

namespace SmartScada.App.ViewModels.Pages.Devices;

public partial class DeviceCommandViewModel : ViewModelBase
{
    private readonly IDeviceCommandService commandService;
    private DeviceId? deviceId;

    public DeviceCommandViewModel(IDeviceCommandService commandService)     
    {
        this.commandService = commandService;
    }

    public void SetDevice(DeviceId id)
    {
        deviceId = id;
    }

    [RelayCommand]
    private async Task StartAsync()
    {
        await SendCommandAsync("Start");
    }

    [RelayCommand]
    private async Task StopAsync()
    {
        await SendCommandAsync("Stop");
    }

    [RelayCommand]
    private async Task ResetAsync()
    {
        await SendCommandAsync("Reset");
    }

    [RelayCommand]
    private async Task HomeAsync()
    {
        await SendCommandAsync("Home");
    }

    private async Task SendCommandAsync(string commandName)
    {
        if (deviceId is null)
            return;

        await RunBusyAsync(async () =>
        {
            var cmd = new DeviceCommand(commandName);
            await commandService.SendCommandAsync(deviceId, cmd);
        }, $"发送命令: {commandName}");
    }
}
