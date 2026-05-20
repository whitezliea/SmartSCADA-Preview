using SmartScada.Application.Interfaces.Logs;
using SmartScada.Domain.Devices;

namespace SmartScada.Simulator.TestData;

public static class DemoDeviceSeed
{
    public static IReadOnlyList<Device> CreateDevices()
    {
        ScadaLogger.Debug("DemoDeviceSeed: 创建模拟设备 (PLC/Vision/Conveyor/Cylinder/Robot)");

        var plc = new Device(
            new DeviceId("PLC-001"),
            "主 PLC",
            DeviceType.PLC,
            "127.0.0.1",
            502);
        plc.UpdateConnectionStatus(DeviceConnectionStatus.Connected);
        plc.UpdateStatus(DeviceStatus.Online);

        var vision = new Device(
            new DeviceId("VISION-001"),
            "Vision01",
            DeviceType.Vision,
            "127.0.0.1",
            9000);
        vision.UpdateConnectionStatus(DeviceConnectionStatus.Connected);
        vision.UpdateStatus(DeviceStatus.Running);

        var conveyor = new Device(
            new DeviceId("CONVEYOR-001"),
            "Conveyor01",
            DeviceType.Conveyor,
            "127.0.0.1",
            1502);
        conveyor.UpdateConnectionStatus(DeviceConnectionStatus.Connected);
        conveyor.UpdateStatus(DeviceStatus.Running);

        var cylinder = new Device(
            new DeviceId("CYLINDER-001"),
            "Cylinder01",
            DeviceType.IO,
            "127.0.0.1",
            1503);
        cylinder.UpdateConnectionStatus(DeviceConnectionStatus.Connected);
        cylinder.UpdateStatus(DeviceStatus.Home);

        var robot = new Device(
            new DeviceId("ROBOT-001"),
            "Robot01",
            DeviceType.Robot,
            "127.0.0.1",
            1504);
        robot.UpdateConnectionStatus(DeviceConnectionStatus.Connected);
        robot.UpdateStatus(DeviceStatus.Idle);

        return new[] { conveyor, cylinder, vision, robot, plc };
    }
}
