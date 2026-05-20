using SmartScada.Domain.Tags;

namespace SmartScada.Simulator.TestData;

public static class DemoTagSeed
{
    public static IReadOnlyList<Tag> CreateTags()
    {
        var now = DateTime.UtcNow;

        var tags = new List<Tag>
        {
            Create("TAG-MACHINE-RUNNING", "Machine.Running", "Machine Running", TagDataType.Bool, TagSource.PLC, false, true, false, now),
            Create("TAG-MACHINE-START", "Machine.StartCommand", "Legacy Start Command", TagDataType.Bool, TagSource.PLC, false, true, false, now),
            Create("TAG-MACHINE-STOP", "Machine.StopCommand", "Legacy Stop Command", TagDataType.Bool, TagSource.PLC, false, true, false, now),
            Create("TAG-MACHINE-AUTOMODE", "Machine.AutoMode", "Machine Auto Mode", TagDataType.Bool, TagSource.PLC, true, true, true, now),
            Create("TAG-MACHINE-READY-TO-START", "Machine.ReadyToStart", "Machine Ready To Start", TagDataType.Bool, TagSource.PLC, false, false, true, now),
            Create("TAG-MACHINE-START-REJECT-REASON", "Machine.StartRejectReason", "Machine Start Reject Reason", TagDataType.String, TagSource.PLC, string.Empty, false, true, now),

            CreateCommandTag("Start", "Request", TagDataType.Bool, false, true, now),
            CreateCommandTag("Start", "Ack", TagDataType.Bool, false, false, now),
            CreateCommandTag("Start", "Done", TagDataType.Bool, false, false, now),
            CreateCommandTag("Start", "Error", TagDataType.Bool, false, false, now),
            CreateCommandTag("Start", "ErrorCode", TagDataType.String, string.Empty, false, now),
            CreateCommandTag("Stop", "Request", TagDataType.Bool, false, true, now),
            CreateCommandTag("Stop", "Ack", TagDataType.Bool, false, false, now),
            CreateCommandTag("Stop", "Done", TagDataType.Bool, false, false, now),
            CreateCommandTag("Stop", "Error", TagDataType.Bool, false, false, now),
            CreateCommandTag("Stop", "ErrorCode", TagDataType.String, string.Empty, false, now),
            CreateCommandTag("Reset", "Request", TagDataType.Bool, false, true, now),
            CreateCommandTag("Reset", "Ack", TagDataType.Bool, false, false, now),
            CreateCommandTag("Reset", "Done", TagDataType.Bool, false, false, now),
            CreateCommandTag("Reset", "Error", TagDataType.Bool, false, false, now),
            CreateCommandTag("Reset", "ErrorCode", TagDataType.String, string.Empty, false, now),

            Create("TAG-PLC-HEARTBEAT", "PLC.Heartbeat", "PLC Heartbeat", TagDataType.Int32, TagSource.PLC, 0, true, false, now),
            Create("TAG-TEMP", "Process.Temperature", "Process Temperature", TagDataType.Float64, TagSource.PLC, 25.0, true, true, now),
            Create("TAG-PRESSURE", "Process.Pressure", "Process Pressure", TagDataType.Float64, TagSource.PLC, 0.5, true, true, now),
            Create("TAG-PRESSURE-VALUE", "Pressure.Value", "Pressure Value", TagDataType.Float64, TagSource.PLC, 0.65, true, true, now),
            Create("TAG-LINE-SPEED", "Line.Speed", "Line Speed", TagDataType.Float64, TagSource.PLC, 0.0, true, false, now),
            Create("TAG-LINE-BLOCKED", "Line.Blocked", "Line Blocked", TagDataType.Bool, TagSource.PLC, false, true, true, now),
            Create("TAG-LINE-BLOCKED-REASON", "Line.BlockedReason", "Line Blocked Reason", TagDataType.String, TagSource.PLC, string.Empty, false, true, now),
            Create("TAG-LINE-STARVED", "Line.Starved", "Line Starved", TagDataType.Bool, TagSource.PLC, false, true, true, now),

            Create("TAG-CONVEYOR-SPEED", "Conveyor01.Speed", "Conveyor01 Speed", TagDataType.Float64, TagSource.PLC, 0.0, true, false, now),
            Create("TAG-CONVEYOR-RUNNING", "Conveyor01.Running", "Conveyor01 Running", TagDataType.Bool, TagSource.PLC, false, true, false, now),
            Create("TAG-CONVEYOR-FAULT", "Conveyor01.Fault", "Conveyor01 Fault", TagDataType.Bool, TagSource.PLC, false, true, true, now),
            Create("TAG-PHOTOEYE-PRESENT", "Photoeye.ProductPresent", "Product Present Photoeye", TagDataType.Bool, TagSource.PLC, false, true, false, now),
            Create("TAG-CYLINDER-HOME", "Cylinder01.Home", "Cylinder01 Home", TagDataType.Bool, TagSource.PLC, true, true, false, now),

            Create("TAG-EJECTOR-ACTUATE", "Ejector.Actuate", "Ejector Actuate", TagDataType.Bool, TagSource.PLC, false, true, false, now),
            Create("TAG-EJECTOR-HOME", "Ejector.Home", "Ejector Home", TagDataType.Bool, TagSource.PLC, true, false, false, now),
            Create("TAG-EJECTOR-DONE", "Ejector.Done", "Ejector Done", TagDataType.Bool, TagSource.PLC, false, false, false, now),
            Create("TAG-EJECTOR-FAULT", "Ejector.Fault", "Ejector Fault", TagDataType.Bool, TagSource.PLC, false, true, true, now),
            Create("TAG-NGBIN-COUNT", "NgBin.Count", "NG Bin Count", TagDataType.Int32, TagSource.PLC, 0, false, false, now),
            Create("TAG-NGBIN-FULL", "NgBin.Full", "NG Bin Full", TagDataType.Bool, TagSource.PLC, false, false, true, now),

            Create("TAG-VISION-RUNNING", "Vision01.Running", "Vision01 Running", TagDataType.Bool, TagSource.PLC, true, true, false, now),
            Create("TAG-VISION-TRIGGER", "Vision.Trigger", "Vision Trigger", TagDataType.Bool, TagSource.PLC, false, true, false, now),
            Create("TAG-VISION-TRIGGERID", "Vision.TriggerId", "Vision Trigger Id", TagDataType.String, TagSource.PLC, string.Empty, false, false, now),
            Create("TAG-VISION-PRODUCTSN", "Vision.ProductSn", "Vision Product SN", TagDataType.String, TagSource.PLC, string.Empty, false, false, now),
            Create("TAG-VISION-BUSY", "Vision.Busy", "Vision Busy", TagDataType.Bool, TagSource.Vision, false, true, false, now),
            Create("TAG-VISION-DONE", "Vision.Done", "Vision Done", TagDataType.Bool, TagSource.Vision, false, true, false, now),
            Create("TAG-VISION-RESULT", "Vision.Result", "Vision Result", TagDataType.String, TagSource.Vision, "IDLE", false, false, now),
            Create("TAG-VISION-NGCODE", "Vision.NgCode", "Vision NG Code", TagDataType.String, TagSource.Vision, string.Empty, true, false, now),
            Create("TAG-VISION-ERROR", "Vision.Error", "Vision Error", TagDataType.Bool, TagSource.Vision, false, false, true, now),
            Create("TAG-VISION-ERRORCODE", "Vision.ErrorCode", "Vision Error Code", TagDataType.String, TagSource.Vision, string.Empty, false, true, now),
            Create("TAG-VISION-TIMEOUT", "Vision.Timeout", "Vision Timeout", TagDataType.Bool, TagSource.Vision, false, false, true, now),
            Create("TAG-VISION-RESULT-TRIGGERID", "Vision.ResultTriggerId", "Vision Result Trigger Id", TagDataType.String, TagSource.Vision, string.Empty, false, false, now),

            Create("TAG-ROBOT-IDLE", "Robot01.Idle", "Robot01 Idle", TagDataType.Bool, TagSource.PLC, true, true, false, now),
            Create("TAG-MES-WORKORDER", "Mes.WorkOrder", "MES Current Work Order", TagDataType.String, TagSource.MES, "WO001", false, false, now),
            Create("TAG-MES-ONLINE", "Mes.Online", "MES Online", TagDataType.Bool, TagSource.MES, true, true, false, now),
            Create("TAG-WORKORDER-LOADED", "WorkOrder.Loaded", "Work Order Loaded", TagDataType.Bool, TagSource.MES, false, false, true, now),
            Create("TAG-WORKORDER-NO", "WorkOrder.No", "Work Order No", TagDataType.String, TagSource.MES, string.Empty, false, false, now),
            Create("TAG-WORKORDER-PRODUCTCODE", "WorkOrder.ProductCode", "Work Order Product Code", TagDataType.String, TagSource.MES, string.Empty, false, false, now),
            Create("TAG-RECIPE-SELECTEDID", "Recipe.SelectedId", "Recipe Selected Id", TagDataType.String, TagSource.PLC, "Recipe-A", true, false, now),
            Create("TAG-RECIPE-ACTIVEID", "Recipe.ActiveId", "Recipe Active Id", TagDataType.String, TagSource.PLC, "Recipe-A", false, false, now),
            Create("TAG-RECIPE-MATCHRESULT", "Recipe.MatchResult", "Recipe Match Result", TagDataType.Bool, TagSource.PLC, true, false, true, now),
            Create("TAG-PRODUCTION-COUNT", "Production.Count", "Production Count", TagDataType.Int32, TagSource.PLC, 0, true, false, now),
        };

        AddSyntheticProcessTags(tags, now, targetCount: 60);
        return tags;
    }

    private static Tag Create(
        string id,
        string name,
        string displayName,
        TagDataType dataType,
        TagSource source,
        object value,
        bool isWritable,
        bool alarmEnabled,
        DateTime timestamp) =>
        new(new TagId(id), name, displayName, dataType, source, new TagValue(value, timestamp), isWritable, alarmEnabled);

    private static Tag CreateCommandTag(
        string command,
        string signal,
        TagDataType dataType,
        object value,
        bool isWritable,
        DateTime timestamp) =>
        Create(
            $"TAG-COMMAND-{command.ToUpperInvariant()}-{signal.ToUpperInvariant()}",
            $"Command.{command}.{signal}",
            $"{command} {signal}",
            dataType,
            TagSource.PLC,
            value,
            isWritable,
            signal is "Error",
            timestamp);

    private static void AddSyntheticProcessTags(
        List<Tag> tags,
        DateTime timestamp,
        int targetCount)
    {
        var index = 1;
        while (tags.Count < targetCount)
        {
            var tagName = $"Process.LoadAnalog{index:000}";
            tags.Add(Create(
                $"TAG-PROCESS-LOAD-ANALOG-{index:000}",
                tagName,
                $"Synthetic Analog {index:000}",
                TagDataType.Float64,
                TagSource.PLC,
                Math.Round(10 + index * 0.1, 2),
                true,
                false,
                timestamp));
            index++;

            if (tags.Count >= targetCount)
                break;

            var boolName = $"Process.LoadSwitch{index:000}";
            tags.Add(Create(
                $"TAG-PROCESS-LOAD-SWITCH-{index:000}",
                boolName,
                $"Synthetic Switch {index:000}",
                TagDataType.Bool,
                TagSource.PLC,
                false,
                true,
                false,
                timestamp));
            index++;
        }
    }
}
