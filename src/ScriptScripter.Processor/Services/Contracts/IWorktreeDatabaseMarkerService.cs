using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ScriptScripter.Processor.Services.Contracts
{
    public interface IWorktreeDatabaseMarkerService
    {
        /// <summary>
        /// Reads <paramref name="worktreeRoot"/>'s <c>.worktree-db.json</c>. Never throws: a missing, declined,
        /// malformed or incomplete file all read as not isolated, so a half-written marker falls back to the
        /// registered (shared) database exactly as a worktree without one does today.
        /// </summary>
        Dto.WorktreeDatabaseMarker Read(string worktreeRoot);
    }
}
