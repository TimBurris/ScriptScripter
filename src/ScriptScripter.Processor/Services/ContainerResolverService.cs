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

        public ContainerResolverService(Data.Contracts.IScriptContainerRepository scriptContainerRepository,
            Contracts.IWorktreeResolverService worktreeResolverService)
        {
            _scriptContainerRepository = scriptContainerRepository;
            _worktreeResolverService = worktreeResolverService;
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
            return new Data.Models.ScriptContainer()
            {
                ContainerUid = matchedContainer.ContainerUid,
                DatabaseName = matchedContainer.DatabaseName,
                CustomServerConnectionParameters = matchedContainer.CustomServerConnectionParameters,
                ScriptContainerPath = originalPath,
            };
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

            return allContainers
                .Where(x => PathsMatch(x.ScriptContainerPath, worktreeResolution.CandidatePath))
                .Where(x => x.ContainerUid != container.ContainerUid)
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
