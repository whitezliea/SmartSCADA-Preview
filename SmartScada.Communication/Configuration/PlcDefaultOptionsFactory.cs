namespace SmartScada.Communication.Configuration;

public static class PlcDefaultOptionsFactory
{
    public static PlcOptions Create()
    {
        return new PlcOptions
        {
            Devices =
            {
                new PlcDeviceOptions
                {
                    DeviceId = "PLC-001",
                    Name = "主 PLC",
                    Protocol = "ModbusTcp",
                    Host = "127.0.0.1",
                    Port = 502,
                    TimeoutMs = 1000,
                    SlaveId = 1,
                    Enabled = true
                }
            },
            Tags =
            {
                new PlcTagOptions { Name = "Machine.Running", DeviceId = "PLC-001", Address = "1:00001", DataType = "Bool", ScanRateMs = 500, IsWritable = true },
                new PlcTagOptions { Name = "Machine.StartCommand", DeviceId = "PLC-001", Address = "1:00002", DataType = "Bool", ScanRateMs = 500, IsWritable = true },
                new PlcTagOptions { Name = "Machine.StopCommand", DeviceId = "PLC-001", Address = "1:00003", DataType = "Bool", ScanRateMs = 500, IsWritable = true },
                new PlcTagOptions { Name = "Machine.ResetCommand", DeviceId = "PLC-001", Address = "1:00009", DataType = "Bool", ScanRateMs = 500, IsWritable = true },
                new PlcTagOptions { Name = "Process.Temperature", DeviceId = "PLC-001", Address = "1:40001", DataType = "Float32", ScanRateMs = 1000, IsWritable = true },
                new PlcTagOptions { Name = "Process.Pressure", DeviceId = "PLC-001", Address = "1:40003", DataType = "Float32", ScanRateMs = 1000, IsWritable = true },
                new PlcTagOptions { Name = "Pressure.Value", DeviceId = "PLC-001", Address = "1:40005", DataType = "Float32", ScanRateMs = 1000, IsWritable = true },
                new PlcTagOptions { Name = "Line.Speed", DeviceId = "PLC-001", Address = "1:40007", DataType = "Float32", ScanRateMs = 1000, IsWritable = true },
                new PlcTagOptions { Name = "Conveyor01.Speed", DeviceId = "PLC-001", Address = "1:40009", DataType = "Float32", ScanRateMs = 1000, IsWritable = true },
                new PlcTagOptions { Name = "Conveyor01.Running", DeviceId = "PLC-001", Address = "1:00004", DataType = "Bool", ScanRateMs = 500, IsWritable = true },
                new PlcTagOptions { Name = "Conveyor01.Fault", DeviceId = "PLC-001", Address = "1:00005", DataType = "Bool", ScanRateMs = 500, IsWritable = true },
                new PlcTagOptions { Name = "Cylinder01.Home", DeviceId = "PLC-001", Address = "1:00006", DataType = "Bool", ScanRateMs = 500, IsWritable = true },
                new PlcTagOptions { Name = "Vision01.Running", DeviceId = "PLC-001", Address = "1:00007", DataType = "Bool", ScanRateMs = 500, IsWritable = true },
                new PlcTagOptions { Name = "Robot01.Idle", DeviceId = "PLC-001", Address = "1:00008", DataType = "Bool", ScanRateMs = 500, IsWritable = true },
                new PlcTagOptions { Name = "Production.Count", DeviceId = "PLC-001", Address = "1:40011", DataType = "Int32", ScanRateMs = 1000, IsWritable = true }
            }
        };
    }
}
