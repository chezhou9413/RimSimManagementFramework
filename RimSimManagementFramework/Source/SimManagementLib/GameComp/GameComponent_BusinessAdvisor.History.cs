using System;
using System.Linq;
using SimManagementLib.BusinessAdvisor;

namespace SimManagementLib.GameComp
{
    //约束长任务重复发送的历史，界面仍保留完整的活动记录。
    public sealed partial class GameComponent_BusinessAdvisor
    {
        //仅压缩已读过的上下文，最新一轮工具结果原样保留。
        private void CompactTaskHistory()
        {
            if (wire.Count < 3 || wire.Sum(e => e.text.Length) <= 100000) return;
            var latest = wire[^1];
            var previous = wire.Take(wire.Count - 1).ToList();
            var requests = messages.Where(e => e.role == "user" && e.text != taskRequest).TakeLast(3).ToList();
            var marked = messages.LastOrDefault(e => e.role == "user" && e.text.Contains("玩家标记区块"));
            if (marked != null && marked.text != taskRequest && !requests.Contains(marked)) requests.Insert(0, marked);
            var execution = previous.Where(e => e.role == "user" &&
                (e.text.StartsWith("已批准步骤的实际执行结果", StringComparison.Ordinal)
                || e.text.StartsWith("执行器错误反馈", StringComparison.Ordinal)
                || e.text.StartsWith("此前执行记录", StringComparison.Ordinal)))
                .TakeLast(8).Select(e => Short(e.text, 2400)).ToList();
            var recent = previous.Where(e => e.role == "assistant").TakeLast(3).Select(e => Short(e.text, 1200));
            wire.Clear();
            wire.Add(new AdvisorEntry { role = "user", text = profile + "\n此前玩家要求与标记\n"
                + string.Join("\n", requests.Select(e => e.text)) + "\n当前任务，以本条要求为准\n" + taskRequest });
            wire.Add(new AdvisorEntry { role = "user", text = "此前执行记录与进度摘录，可能不完整。先核实状态，避免重复执行。\n"
                + string.Join("\n", execution) + "\n此前助手回复摘录，不代表已执行\n" + string.Join("\n", recent) });
            wire.Add(latest);
            lastGodMode = null;
            lastAutoApproval = null;
            AddActivity("上下文", "已压缩历史查询，保留本次要求、玩家标记、执行进度和最新结果。");
        }
    }
}
