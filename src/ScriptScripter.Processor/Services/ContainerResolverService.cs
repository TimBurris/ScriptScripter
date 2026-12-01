using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ScriptScripter.Processor.Services
{
    public class ContainerResolverService : Contracts.IContainerResolverService
    {
        private readonly Data.Contracts.IScriptContainerRepository _scriptContainerRepository;
        private readonly Contracts.IWorktreeResolverService _worktreeResolverService;
        private readonly Contracts.IWorktreeDatabaseMarkerService _worktreeDatabaseMarkerService;

        public ContainerResolverService(Data.Contracts.IScriptContainerRepository scriptContainerRepository,
            Contracts.IWorktreeResolverService worktreeResolverService,
            Contracts.IWorktreeDatabaseMarkerService worktreeDatabaseMarkerService)
        {
            _scriptContainerRepository = scriptContainerRepository;
            _worktreeResolverService = worktreeResolverService;
            _worktreeDatabaseMarkerService = worktreeDatabaseMarkerService;
        }

        public Dto.ContainerResolutionResult ResolveForPath(string path)
        {
            var allContainers = _scriptContainerRepository.GetAll().ToList();

            var exactMatches = allContainers
                .Where(x => PathsMatch(x.ScriptContainerPath, path))
                .ToList();

            if (exactMatches.Any())
            {
                return new Dto.ContainerResolutionResult() { Matches = exactMatches };
            }

            var worktreeResolution = _worktreeResolverService.ResolveWorktreeCandidatePath(path);

            if (!worktreeResolution.IsWorktree)
            {
                return new Dto.ContainerResolutionResult() { Matches = new List<Data.Models.ScriptContainer>(), IsWorktree = false };
            }

            var candidateMatches = allContainers
                .Where(x => PathsMatch(x.ScriptContainerPath, worktreeResolution.CandidatePath))
                .ToList();

            return new Dto.ContainerResolutionResult()
            {
                Matches = candidateMatches,
                IsWorktree = true,
                //note: GetFileName is pure string work here, not filesystem access
                WorktreeName = System.IO.Path.GetFileName(worktreeResolution.WorktreeRoot),
                WorktreeRoot = worktreeResolution.WorktreeRoot,
                MainCheckoutRoot = worktreeResolution.MainCheckoutRoot,
                CandidatePath = worktreeResolution.CandidatePath,
            };
        }

        public Data.Models.ScriptContainer BuildTransientWorktreeContainer(Data.Models.ScriptContainer matchedContainer, string originalPath)
        {
            return CloneForWorktree(matchedContainer, originalPath, this.IsolatedDatabaseNameFor(matchedContainer, originalPath) ?? matchedContainer.DatabaseName);
        }

        private static Data.Models.ScriptContainer CloneForWorktree(Data.Models.ScriptContainer container, string worktreePath, string databaseName)
        {
            return new Data.Models.ScriptContainer()
            {
                ContainerUid = container.ContainerUid,
                DatabaseName = databaseName,
                CustomServerConnectionParameters = container.CustomServerConnectionParameters,
                ScriptContainerPath = worktreePath,
            };
        }

        /// <summary>
        /// The worktree's own copy of <paramref name="container"/>'s database, or null when the worktree is not
        /// isolated or its marker lists no copy of that database (an unlisted database stays shared). Nothing about
        /// a copy is ever persisted: the marker is the only record, so deleting the worktree leaves no registration behind.
        /// </summary>
        private string IsolatedDatabaseNameFor(Data.Models.ScriptContainer container, string worktreePath)
        {
            var worktree = _worktreeResolverService.ResolveWorktreeCandidatePath(worktreePath);
            if (!worktree.IsWorktree)
                return null;

            var marker = _worktreeDatabaseMarkerService.Read(worktree.WorktreeRoot);
            if (!marker.IsIsolated)
                return null;

            return CopyNameFor(marker, container);
        }

        private static string CopyNameFor(Dto.WorktreeDatabaseMarker marker, Data.Models.ScriptContainer container)
        {
            return marker.Databases
                .FirstOrDefault(x => string.Equals(x.Source, container.DatabaseName, StringComparison.OrdinalIgnoreCase))
                ?.Database;
        }

        public IEnumerable<Data.Models.ScriptContainer> GetSiblings(Data.Models.ScriptContainer container)
        {
            var allContainers = _scriptContainerRepository.GetAll().ToList();

            var directMatches = allContainers
                .Where(x => PathsMatch(x.ScriptContainerPath, container.ScriptContainerPath))
                .Where(x => x.ContainerUid != container.ContainerUid)
                .ToList();

            if (directMatches.Any())
                return directMatches;

            var worktreeResolution = _worktreeResolverService.ResolveWorktreeCandidatePath(container.ScriptContainerPath);

            if (!worktreeResolution.IsWorktree)
                return Enumerable.Empty<Data.Models.ScriptContainer>();

            var siblings = allContainers
                .Where(x => PathsMatch(x.ScriptContainerPath, worktreeResolution.CandidatePath))
                .Where(x => x.ContainerUid != container.ContainerUid)
                .ToList();

            //note: for an isolated worktree each sibling must be its own copy too, or "apply to every copy" would
            //quietly apply this worktree's scripts to the shared database. A non-isolated worktree keeps returning
            //the configured containers untouched, as before.
            var marker = _worktreeDatabaseMarkerService.Read(worktreeResolution.WorktreeRoot);
            if (!marker.IsIsolated)
                return siblings;

            return siblings
                .Select(x =>
                {
                    var copy = CopyNameFor(marker, x);
                    return copy == null ? x : CloneForWorktree(x, container.ScriptContainerPath, copy);
                })
                .ToList();
        }

        /// <summary>
        /// Case-insensitive path comparison with trailing directory separators trimmed.
        /// </summary>
        private static bool PathsMatch(string pathA, string pathB)
        {
            return string.Equals(TrimTrailingSeparators(pathA), TrimTrailingSeparators(pathB), StringComparison.OrdinalIgnoreCase);
        }

        private static string TrimTrailingSeparators(string path)
        {
            return path?.TrimEnd('\\', '/');
        }
    }
}
