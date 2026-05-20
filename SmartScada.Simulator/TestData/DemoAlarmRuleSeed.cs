using SmartScada.Domain.Alarms;

namespace SmartScada.Simulator.TestData;

public static class DemoAlarmRuleSeed
{
    public static IReadOnlyList<AlarmRule> CreateRules() =>
        new[]
        {
            new AlarmRule(
                ruleId: "ALM-HIGH-TEMP",
                tagName: "Process.Temperature",
                condition: AlarmCondition.GreaterThan,
                threshold: 80.0,
                messageTemplate: "工艺温度过高：{Value}，阈值：{Threshold}",
                severity: AlarmLevel.Warning,
                enabled: true,
                deadband: 0.5,
                delayMs: 1000,
                hysteresis: 0.5),

            new AlarmRule(
                ruleId: "ALM-LOW-PRESSURE",
                tagName: "Process.Pressure",
                condition: AlarmCondition.LessThan,
                threshold: 0.2,
                messageTemplate: "工艺压力过低：{Value}，阈值：{Threshold}",
                severity: AlarmLevel.Warning,
                enabled: true,
                deadband: 0.02,
                delayMs: 500,
                hysteresis: 0.02),

            new AlarmRule(
                ruleId: "ALM-HIGH-PRESSURE",
                tagName: "Pressure.Value",
                condition: AlarmCondition.GreaterThan,
                threshold: 0.8,
                messageTemplate: "工艺压力过高：{Value}，阈值：{Threshold}",
                severity: AlarmLevel.Warning,
                enabled: true,
                deadband: 0.02,
                delayMs: 500,
                hysteresis: 0.02),

            new AlarmRule(
                ruleId: "ALM-CONVEYOR-FAULT",
                tagName: "Conveyor01.Fault",
                condition: AlarmCondition.OnTrue,
                threshold: true,
                messageTemplate: "Conveyor01 故障信号触发",
                severity: AlarmLevel.Critical),

            new AlarmRule(
                ruleId: "ALM-PLC-QUALITY-BAD",
                tagName: "Machine.Running",
                condition: AlarmCondition.QualityBad,
                threshold: null,
                messageTemplate: "PLC 通信质量异常：{TagName} Quality={Quality}",
                severity: AlarmLevel.Critical,
                enabled: true,
                delayMs: 1000)
        };
}
