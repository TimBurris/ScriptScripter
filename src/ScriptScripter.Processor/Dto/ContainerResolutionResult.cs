using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ScriptScripter.Processor.Dto
{
    /// <summary>
    /// Result of <see cref="Services.Contracts.IContainerResolverService.ResolveForPath(string)"/>: the
    /// configured containers matching the searched path (0/1/many), plus - when the match came from the
    /// worktree fallback rather than an exact match - the same worktree diagnostics
    /// <see cref="WorktreeResolutionResult"/> carries, for the caller's not-found dialog and transient
    /// container construction.
    /// </summary>
    public class ContainerResolutionResult
    {
        public List<Data.Models.ScriptContainer> Matches { get; set; }

        public bool IsWorktree { get; set; }
        /// <summary>
        /// The worktree's folder name, derived from <see cref="WorktreeRoot"/>. Only set when <see cref="IsWorktree"/> is true.
        /// </summary>
        public string WorktreeName { get; set; }
        /// <summary>
        /// The directory (containing the `.git` file) that was found while walking up from the searched path.
        /// </summary>
        public string WorktreeRoot { get; set; }
        /// <summary>
        /// The root of the main checkout that the worktree's `.git` file resolves back to.
        /// </summary>
        public string MainCheckoutRoot { get; set; }
        /// <summary>
        /// The searched path, re-rooted under <see cref="MainCheckoutRoot"/> in place of <see cref="WorktreeRoot"/>.
        /// </summary>
        public string CandidatePath { get; set; }
    }
}
