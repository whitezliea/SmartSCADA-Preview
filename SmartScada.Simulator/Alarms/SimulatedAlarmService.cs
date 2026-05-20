using SmartScada.Application.Interfaces.Alarms;
using SmartScada.Application.Interfaces.Logs;
using SmartScada.Application.Interfaces.Tags;
using SmartScada.Domain.Alarms;
using SmartScada.Domain.Common;
using SmartScada.Domain.Tags;
using System;
using System.Collections.Generic;
using System.Text;
using SmartScada.Simulator.TestData;

/*
 * - 当前没有数据库，也没有完整报警定义表。
- 报警规则只服务于模拟演示。
- 你正在跑最小闭环，不需要过早抽象复杂报警引擎。
 */
namespace SmartScada.Simulator.Alarms
{
    public sealed class SimulatedAlarmService : IAlarmQueryService, IAlarmCommandService
    {
        private readonly ITagQueryService tagQueryService;
        private readonly List<Alarm> alarms = new();

        public SimulatedAlarmService(ITagQueryService tagQueryService)
        {
            this.tagQueryService = tagQueryService;
            ScadaLogger.Debug("SimulatedAlarm: 初始化报警服务，注入 Demo 报警数据");
            SeedDemoAlarms();
        }

        public Task<Result> AcknowledgeAlarmAsync(AlarmId alarmId, string acknowledgedBy)
        {
            ScadaLogger.Debug($"SimulatedAlarm: 确认报警 → {alarmId.Value}, 操作人={acknowledgedBy}");
            var alarm = alarms.FirstOrDefault(x => x.Id.Equals(alarmId));
            if (alarm is null)
            {
                return Task.FromResult(Result.Failure("Alarm not found"));
            }

            alarm.Acknowledge(acknowledgedBy);
            return Task.FromResult(Result.Success());
        }

        public Task<Result> ClearAlarmAsync(AlarmId alarmId)
        {
            ScadaLogger.Debug($"SimulatedAlarm: 清除报警 → {alarmId.Value}");
            var alarm = alarms.FirstOrDefault(x => x.Id.Equals(alarmId));
            if (alarm is null)
            {
                return Task.FromResult(Result.Failure("Alarm not found"));
            }
            alarm.Clear();
            return Task.FromResult(Result.Success());
        }

        public async Task<IReadOnlyList<Alarm>> GetActiveAlarmsAsync()
        {
            await EvaluateTagsAsync();
            return alarms
                .Where(x => x.Status is AlarmStatus.Active or AlarmStatus.Acknowledged)
                .OrderByDescending(x => x.RaisedAt)
                .ToArray();
        }

        public Task<Alarm?> GetAlarmAsync(AlarmId alarmId)
        {
            return Task.FromResult(alarms.FirstOrDefault(x => x.Id.Equals(alarmId)));
        }

        public async Task<IReadOnlyList<Alarm>> GetAllAlarmsAsync()
        {
            await EvaluateTagsAsync();
            return alarms
                .OrderByDescending(x => x.RaisedAt)
                .ToArray();
        }

        public Task<Result> SuppressAlarmAsync(AlarmId alarmId)
        {
            return Task.FromResult(Result.Success());
        }

        private void SeedDemoAlarms()
        {
            if (alarms.Count > 0)
            {
                return;
            }

            alarms.AddRange(DemoAlarmSeed.CreateInitialAlarms());
        }

        public Task<Result<Alarm>> RaiseAlarmAsync(
            string source,
            string alarmCode,
            AlarmLevel level,
            string message,
            string? tagName = null,
            string? deviceId = null)
        {
            var existing = alarms
                .Where(x => x.Id.Value.StartsWith(alarmCode, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(x => x.RaisedAt)
                .FirstOrDefault(x => x.Status is AlarmStatus.Active or AlarmStatus.Acknowledged);

            if (existing is not null)
                return Task.FromResult(Result<Alarm>.Success(existing));

            var alarm = new Alarm(
                new AlarmId($"{alarmCode}-{DateTime.UtcNow:yyyyMMddHHmmssfff}"),
                string.IsNullOrWhiteSpace(tagName) ? source : tagName,
                level,
                message);

            alarms.Add(alarm);
            return Task.FromResult(Result<Alarm>.Success(alarm));
        }

        private async Task EvaluateTagsAsync()
        {
            ScadaLogger.Debug("SimulatedAlarm: 开始评估报警规则 (温度/压力/传送带故障)");
            var tags = await tagQueryService.GetAllTagsAsync();

            var temperature = ReadDouble(tags, "Process.Temperature");
            var pressure = ReadDouble(tags, "Process.Pressure");
            var pressureValue = ReadDouble(tags, "Pressure.Value");
            var conveyorFault = ReadBool(tags, "Conveyor01.Fault");

            EvaluateRule(
                ruleKey: "ALM-HIGH-TEMP",
                tagName: "Process.Temperature",
                isActive: temperature > 80,
                level: AlarmLevel.Warning,
                message: $"工艺温度过高：{temperature}");

            EvaluateRule(
                ruleKey: "ALM-LOW-PRESSURE",
                tagName: "Process.Pressure",
                isActive: pressure < 0.2,
                level: AlarmLevel.Warning,
                message: $"工艺压力过低：{pressure}");

            EvaluateRule(
                ruleKey: "ALM-HIGH-PRESSURE",
                tagName: "Pressure.Value",
                isActive: pressureValue > 0.8,
                level: AlarmLevel.Warning,
                message: $"工艺压力过高：{pressureValue}");

            EvaluateRule(
                ruleKey: "ALM-CONVEYOR-FAULT",
                tagName: "Conveyor01.Fault",
                isActive: conveyorFault,
                level: AlarmLevel.Critical,
                message: "Conveyor01 故障信号触发");

        }




        /// <summary>
        /// 评估报警规则并根据当前状态更新报警列表。
        /// </summary>
        /// <param name="ruleKey">规则的唯一标识键，用于匹配现有的报警记录。</param>
        /// <param name="tagName">与报警关联的标签名称。</param>
        /// <param name="isActive">指示报警当前是否处于激活状态。</param>
        /// <param name="level">报警的严重级别。</param>
        /// <param name="message">报警的描述信息。</param>
        private void EvaluateRule(
            string ruleKey,
            string tagName,
            bool isActive,
            AlarmLevel level,
            string message)
        {
            // 查找具有相同规则键且状态为活跃或已确认的最新现有报警记录
            var existing = alarms
                .Where( x=> x.Id.Value.StartsWith(ruleKey))
                .OrderByDescending(x => x.RaisedAt)
                .FirstOrDefault(x=>x.Status is AlarmStatus.Active or AlarmStatus.Acknowledged);

            // 报警条件成立 且 不存在活跃/已确认报警 → 创建新报警
            if (isActive && existing is null)
            {
                var newAlarm = new Alarm(
                    new AlarmId($"{ruleKey}-{DateTime.UtcNow:yyyyMMddHHmmss}"),
                    tagName,
                    level,
                    message);
                alarms.Add(newAlarm);
                ScadaLogger.Debug($"SimulatedAlarm: 新报警触发 → {newAlarm.Id.Value} [{level}] {message}");
                return;
            }

            // 如果报警不再激活且存在已有的活跃/已确认报警，则清除该报警
            if (!isActive && existing is not null)
            {
                ScadaLogger.Debug($"SimulatedAlarm: 报警条件消失，自动清除 → {existing.Id.Value}");
                existing.Clear();
            }
        }

        private static double ReadDouble(IEnumerable<Tag> tags, string tagName)
        {
            var value = tags.FirstOrDefault(x => x.Name == tagName)?.CurrentValue.Value;

            return value switch
            {
                double d => d,
                float f => f,
                int i => i,
                string s when double.TryParse(s, out var pasrsed) => pasrsed,
                _ => 0
            };
        }

        private static bool ReadBool(IEnumerable<Tag> tags, string tagName)
        {
            var value = tags.FirstOrDefault(x => x.Name == tagName)?.CurrentValue.Value;

            return value switch
            {
                bool b => b,
                string s when bool.TryParse(s, out var parsed) => parsed,
                int i => i != 0,
                _ => false
            };
        }

    }
}


/*
 * 这里有一个重要设计点：EvaluateTagsAsync() 暂时不放进接口。

原因：

UI 目前只需要查询报警，不需要知道“报警如何评估”。
GetAllAlarmsAsync() 内部先评估，再返回结果，能跑通 MVP。
以后如果需要周期扫描，可以再抽出 IAlarmEvaluationService
 */
