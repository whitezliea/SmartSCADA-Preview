using SmartScada.Domain.Alarms;

namespace SmartScada.Simulator.TestData;

public static class DemoAlarmSeed
{
    public static IReadOnlyList<Alarm> CreateInitialAlarms()
    {
        var active = new Alarm(
            new AlarmId("ALM-DEMO-CONVEYOR-OVERLOAD"),
            "Conveyor01.Fault",
            AlarmLevel.Critical,
            "Motor Overload");

        var acknowledged = new Alarm(
            new AlarmId("ALM-DEMO-PRESSURE-HIGH"),
            "Process.Pressure",
            AlarmLevel.Warning,
            "Pressure High");
        acknowledged.Acknowledge("Operator");

        var history = new Alarm(
            new AlarmId("ALM-DEMO-TEMP-HISTORY"),
            "Process.Temperature",
            AlarmLevel.Warning,
            "Temperature High");
        history.Acknowledge("Operator");
        history.Clear();

        return new[] { active, acknowledged, history };
    }
}
