using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ScriptScripter.Processor.Services.Contracts
{
    /// <summary>
    /// Resolves a path (typically from the CLI, e.g. `-a`/`-o`) against the configured script containers,
    /// and finds sibling containers that share a container's script folder. Consolidates the match /
    /// worktree-fallback logic so every caller (the DesktopApp CLI options and the Apply Scripts sibling
    /// lookup) shares one implementation.
    /// </summary>
    public interface IContainerResolverService
    {
        /// <summary>
        /// Matches <paramref name="path"/> against the configured script containers: case-insensitive,
        /// trailing-separator-trimmed comparison against every configured container's ScriptContainerPath.
        /// When that yields no matches, <paramref name="path"/> is checked for a git worktree and, if found,
        /// the match is retried against the worktree's re-rooted main-checkout candidate path.
        /// </summary>
        Dto.ContainerResolutionResult ResolveForPath(string path);

        /// <summary>
        /// Builds a transient, in-memory clone of <paramref name="matchedContainer"/> pointed at
        /// <paramref name="originalPath"/> (the worktree path) rather than the configured path - same
        /// DatabaseName / CustomServerConnectionParameters / ContainerUid as <paramref name="matchedContainer"/>.
        /// Nothing is written to the configuration file.
        /// </summary>
        Data.Models.ScriptContainer BuildTransientWorktreeContainer(Data.Models.ScriptContainer matchedContainer, string originalPath);

        /// <summary>
        /// Other configured containers that resolve to the same script folder as <paramref name="container"/>,
        /// excluding <paramref name="container"/> itself (matched by ContainerUid). Tries a direct path match
        /// first; if that finds nothing, treats <paramref name="container"/>'s own ScriptContainerPath as a
        /// possible worktree path and matches against the resolved candidate path instead.
        /// </summary>
        IEnumerable<Data.Models.ScriptContainer> GetSiblings(Data.Models.ScriptContainer container);
    }
}
