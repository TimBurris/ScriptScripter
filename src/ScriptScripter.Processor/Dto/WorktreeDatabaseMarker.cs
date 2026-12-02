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
    /// <para>
    /// The marker's own "server" is deliberately not carried here. Copies live on the same instance as the source
    /// (the spec's v1 rule: <c>(local)</c> only, no remote servers), so a copy is reached through the registered
    /// container's own server and credentials, with only the database name swapped. Carrying a server nothing reads
    /// would suggest it is honored. The reader still requires the field, so it agrees with DiffNinja on what counts as isolated.
    /// </para>
    /// </summary>
    public class WorktreeDatabaseMarker
    {
        public bool IsIsolated { get; set; }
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
