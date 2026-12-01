using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ScriptScripter.Processor.Dto
{
    /// <summary>
    /// What a worktree's <c>.worktree-db.json</c> says. Only <see cref="IsIsolated"/> markers carry copies; every
    /// other outcome (no file, declined, unreadable) is <see cref="NotIsolated"/> and means "use the registered database".
    /// </summary>
    public class WorktreeDatabaseMarker
    {
        public bool IsIsolated { get; set; }
        public string Server { get; set; }
        public List<IsolatedDatabaseCopy> Databases { get; set; } = new List<IsolatedDatabaseCopy>();

        public static WorktreeDatabaseMarker NotIsolated()
        {
            return new WorktreeDatabaseMarker() { IsIsolated = false };
        }
    }

    public class IsolatedDatabaseCopy
    {
        /// <summary>The shared database the copy was taken from, e.g. "NaviPay". Matches a container's DatabaseName.</summary>
        public string Source { get; set; }
        /// <summary>The worktree's copy, e.g. "NaviPay-WT-my-branch".</summary>
        public string Database { get; set; }
    }
}
