using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using SmartScada.Application.Interfaces.Logs;
using SmartScada.Domain.Logs;
using SmartScada.Infrastructure.Storage.Logs;
using LogLevel = SmartScada.Domain.Logs.LogLevel;

namespace SmartScada.Infrastructure.Logging
{
    /// <summary>
    /// 应用运行时日志服务。
    /// 同时实现 IAppRuntimeLogService (写入) 和 ILogQueryService (查询)。
    /// 内部使用内存环形缓冲区 + Serilog File Sink 双写。
    /// </summary>
    public sealed class AppRuntimeLogService : IAppRuntimeLogService, ILogQueryService
    {
        private readonly ILogger<AppRuntimeLogService> logger;
        private readonly SystemLogRepository? systemLogRepository;

        // 内存环形缓冲区：保留最近N条日志，供UI实时查询
        private readonly ConcurrentQueue<SystemLog> recentLogs = new();
        private const int MaxRecentLogs = 500;

        public AppRuntimeLogService(
            ILogger<AppRuntimeLogService> logger,
            SystemLogRepository? systemLogRepository = null)
        {
            this.logger = logger;
            this.systemLogRepository = systemLogRepository;
        }

        // ═══════════════════════════════════════════
        // IAppRuntimeLogService — 写入
        // ═══════════════════════════════════════════
        public void Log(
            LogLevel level,
            LogModule module,
            string message,
            string? details = null,
            Exception? exception = null,
            // 注意：这里的参数没有 [Caller*] 属性！
            // 因为是实现接口方法，编译器在"调用接口的地方"已经填充了值。
            // 这里如果再加 [Caller*]，反而会在内部调用时覆盖。
            string memberName = "",
            string filePath = "",
            int lineNumber = 0)
        {
            var callerLineStr = lineNumber > 0 ? lineNumber.ToString() : null;

            var systemLog = new SystemLog(
                level: level,
                module: module,
                message: message,
                details: details,
                callerMemberName: string.IsNullOrEmpty(memberName) ? null : memberName,
                callerFilePath: string.IsNullOrEmpty(filePath) ? null : filePath,
                callerLineNumber: callerLineStr);

            // 1. 写入内存缓冲区
            recentLogs.Enqueue(systemLog);
            while (recentLogs.Count > MaxRecentLogs)
                recentLogs.TryDequeue(out _);

            // 2. 写入 Serilog (持久化)
            WriteToSerilog(systemLog, exception, memberName, filePath, lineNumber);

            // 3. 写入 SQLite 结构化日志表。Debug 只保留在内存和文件中，不进入数据库。
            if (systemLogRepository is not null && systemLog.Level != LogLevel.Debug)
                _ = Task.Run(() => systemLogRepository.AppendAsync(systemLog));
        }

        // ═══ 便捷方法 ═══
        // 每个方法都有 Caller Info 参数（来自接口定义），
        // 显式传给 Log()，确保 Log() 不会用自身的默认值覆盖

        public void LogDebug(LogModule module, string message, string? details = null,
            string memberName = "", string filePath = "", int lineNumber = 0)
            => Log(LogLevel.Debug, module, message, details, null,
                  memberName, filePath, lineNumber);

        public void LogInfo(LogModule module, string message, string? details = null,
            string memberName = "", string filePath = "", int lineNumber = 0)
            => Log(LogLevel.Info, module, message, details, null,
                  memberName, filePath, lineNumber);

        public void LogWarning(LogModule module, string message, string? details = null,
            string memberName = "", string filePath = "", int lineNumber = 0)
            => Log(LogLevel.Warning, module, message, details, null,
                  memberName, filePath, lineNumber);

        public void LogError(LogModule module, string message,
                             Exception? exception = null, string? details = null,
            string memberName = "", string filePath = "", int lineNumber = 0)
            => Log(LogLevel.Error, module, message, details, exception,
                  memberName, filePath, lineNumber);

        public void LogFatal(LogModule module, string message,
                             Exception? exception = null, string? details = null,
            string memberName = "", string filePath = "", int lineNumber = 0)
            => Log(LogLevel.Fatal, module, message, details, exception,
                  memberName, filePath, lineNumber);

        // ═══════════════════════════════════════════
        // ILogQueryService — 查询
        // ═══════════════════════════════════════════

        public Task<IReadOnlyList<SystemLog>> GetLogsByLevelAsync(LogLevel level, int count = 100)
        {
            var logs = recentLogs
                .Reverse()
                .Where(log => log.Level == level)
                .Take(count)
                .Reverse()
                .ToList()
                .AsReadOnly();

            return Task.FromResult<IReadOnlyList<SystemLog>>(logs);
        }

        public Task<IReadOnlyList<SystemLog>> GetLogsByModuleAsync(LogModule module, int count = 100)
        {
            var log = recentLogs
                .Reverse()
                .Where(log => log.Module == module)
                .Take (count)
                .Reverse()
                .ToList()
                .AsReadOnly();
            return Task.FromResult<IReadOnlyList<SystemLog>>(log);
        }

        public Task<IReadOnlyList<SystemLog>> GetRecentLogsAsync(int count = 100)
        {
            if (systemLogRepository is not null)
                return systemLogRepository.GetRecentAsync(count);

            var logs = recentLogs
                .Reverse()
                .Take(count)
                .Reverse()
                .ToList()
                .AsReadOnly();

            return Task.FromResult<IReadOnlyList<SystemLog>>(logs);
        }


        // ═══════════════════════════════════════════
        // 内部方法
        // ═══════════════════════════════════════════

        private void WriteToSerilog(
            SystemLog log,
            Exception? exception,
            string memberName,
            string filePath,
            int lineNumber)
        {
            // 使用 ILogger.BeginScope (Microsoft.Extensions.Logging 通用 API)
            // Serilog 通过 Serilog.Extensions.Logging 原生支持 BeginScope，
            // scope 中的属性会自动附加到日志事件，outputTemplate 中的 {Module} 正常渲染
            /*
            调用链路：
AppRuntimeLogService.WriteToSerilog()
  → ILogger.BeginScope(new { Module = "Navigation" })
      → Serilog.Extensions.Logging 捕获 scope
          → 日志事件携带属性 Module="Navigation"
              → outputTemplate [{Module}] 渲染为 [Navigation] 
             */
            // 这些属性可以在 outputTemplate 中通过 {PropertyName} 引用
            var scopeProps = new Dictionary<string, object>
            {
                ["Module"] = log.Module.ToString()
            };

            var shortPath = TrimFilePath(filePath); // ← 截断路径

            if (!string.IsNullOrEmpty(memberName))
                scopeProps["CallerMemberName"] = memberName;

            if (!string.IsNullOrEmpty(shortPath))
            {
                scopeProps["CallerFilePath"] = shortPath;
            }
            else if (!string.IsNullOrEmpty(filePath))
            {
                scopeProps["CallerFilePath"] = filePath;
            }

            if (lineNumber > 0)
                scopeProps["CallerLineNumber"] = lineNumber;

            using var _ = logger.BeginScope(scopeProps);

            var message = exception is null
                ? log.Message
                : $"{log.Message} | 详情: {log.Details}";

            switch (log.Level)
            {
                case LogLevel.Debug:
                    logger.LogDebug("{Message}", message);
                    break;
                case LogLevel.Info:
                    logger.LogInformation("{Message}", message);
                    break;
                case LogLevel.Warning:
                    logger.LogWarning("{Message}", message);
                    break;
                case LogLevel.Error:
                    logger.LogError(exception, "{Message}", message);
                    break;
                case LogLevel.Fatal:
                    logger.LogCritical(exception, "{Message}", message);
                    break;
            }
        }

        /// <summary>
        /// 将绝对路径截断为从解决方案根目录开始的相对路径。
        /// D:\MyCode\GoodProject\SmartScada\SmartScada.App\ViewModels\Page.cs
        /// → SmartScada\SmartScada.App\ViewModels\Page.cs
        /// </summary>
        private static string TrimFilePath(string fullPath, string solutionFolderName = "SmartScada")
        {
            if (string.IsNullOrEmpty(fullPath))
                return fullPath;

            // 找到解决方案文件夹名在路径中的位置
            // 用 \ 或 / 包裹，避免误匹配 "SmartScada.App" 等子串
            var separator = Path.DirectorySeparatorChar;
            var marker = $"{separator}{solutionFolderName}{separator}";
            var idx = fullPath.IndexOf(marker, StringComparison.OrdinalIgnoreCase);

            return idx >= 0
                ? fullPath[(idx + 1)..]   // 跳过开头的 separator，保留 "SmartScada\..."
                : Path.GetFileName(fullPath); // 找不到就退化为只保留文件名
        }
    }
}
