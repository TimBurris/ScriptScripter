using Microsoft.VisualStudio.TestTools.UnitTesting;
using ScriptScripter.Processor.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using FluentAssertions;
using Moq;

namespace ScriptScripter.Processor.Services.Tests
{
    [TestClass]
    public class ContainerResolverServiceTests
    {
        private Mock<Data.Contracts.IScriptContainerRepository> _scriptContainerRepositoryMock;
        private System.IO.Abstractions.TestingHelpers.MockFileSystem _mockFileSystem;
        private WorktreeResolverService _worktreeResolverService;

        //act input
        private List<Data.Models.ScriptContainer> _configuredContainers;

        [TestInitialize]
        public void Init()
        {
            _scriptContainerRepositoryMock = new Mock<Data.Contracts.IScriptContainerRepository>(MockBehavior.Strict);
            _mockFileSystem = new System.IO.Abstractions.TestingHelpers.MockFileSystem();
            _worktreeResolverService = new WorktreeResolverService(_mockFileSystem);

            _configuredContainers = new List<Data.Models.ScriptContainer>();
        }

        private ContainerResolverService CreateService()
        {
            _scriptContainerRepositoryMock.Setup(x => x.GetAll()).Returns(_configuredContainers);
            return new ContainerResolverService(_scriptContainerRepositoryMock.Object, _worktreeResolverService);
        }

        #region ResolveForPath

        [TestMethod]
        public void ResolveForPath_with_one_exact_match_returns_it()
        {
            //arrange
            var broker = new Data.Models.ScriptContainer() { ContainerUid = Guid.NewGuid(), DatabaseName = "SyndeoBroker", ScriptContainerPath = @"C:\Code\Syndeo\Database\Scripts" };
            _configuredContainers.Add(broker);
            var service = this.CreateService();

            //act
            var result = service.ResolveForPath(@"C:\Code\Syndeo\Database\Scripts");

            //assert
            result.Matches.Should().ContainSingle().Which.Should().Be(broker);
            result.IsWorktree.Should().BeFalse();
        }

        [TestMethod]
        public void ResolveForPath_with_several_exact_matches_returns_all_of_them()
        {
            //arrange
            var broker = new Data.Models.ScriptContainer() { ContainerUid = Guid.NewGuid(), DatabaseName = "SyndeoBroker", ScriptContainerPath = @"C:\Code\Syndeo\Database\Scripts" };
            var waste = new Data.Models.ScriptContainer() { ContainerUid = Guid.NewGuid(), DatabaseName = "SyndeoWaste", ScriptContainerPath = @"C:\Code\Syndeo\Database\Scripts" };
            _configuredContainers.Add(broker);
            _configuredContainers.Add(waste);
            var service = this.CreateService();

            //act
            var result = service.ResolveForPath(@"C:\Code\Syndeo\Database\Scripts");

            //assert
            result.Matches.Should().BeEquivalentTo(new[] { broker, waste });
            result.IsWorktree.Should().BeFalse();
        }

        [TestMethod]
        public void ResolveForPath_with_zero_exact_matches_falls_through_to_worktree_match()
        {
            //arrange
            var worktreeRoot = @"C:\Code\Syndeo\.claude\worktrees\script-apply-5fe6ef";
            var gitDirForWorktree = @"C:\Code\Syndeo\.git\worktrees\script-apply-5fe6ef";
            _mockFileSystem.AddFile(worktreeRoot + @"\.git", new System.IO.Abstractions.TestingHelpers.MockFileData("gitdir: " + gitDirForWorktree));
            _mockFileSystem.AddFile(gitDirForWorktree + @"\commondir", new System.IO.Abstractions.TestingHelpers.MockFileData(@"../.."));

            var broker = new Data.Models.ScriptContainer() { ContainerUid = Guid.NewGuid(), DatabaseName = "SyndeoBroker", ScriptContainerPath = @"C:\Code\Syndeo\Database\Scripts" };
            _configuredContainers.Add(broker);
            var service = this.CreateService();

            //act
            var result = service.ResolveForPath(worktreeRoot + @"\Database\Scripts");

            //assert
            result.Matches.Should().ContainSingle().Which.Should().Be(broker);
            result.IsWorktree.Should().BeTrue();
            result.WorktreeName.Should().Be("script-apply-5fe6ef");
            result.WorktreeRoot.Should().Be(worktreeRoot);
            result.MainCheckoutRoot.Should().Be(@"C:\Code\Syndeo");
            result.CandidatePath.Should().Be(@"C:\Code\Syndeo\Database\Scripts");
        }

        [TestMethod]
        public void ResolveForPath_with_zero_matches_and_no_worktree_detected_returns_empty()
        {
            //arrange
            var service = this.CreateService();

            //act
            var result = service.ResolveForPath(@"C:\Code\SomeProject\Database\Scripts");

            //assert
            result.Matches.Should().BeEmpty();
            result.IsWorktree.Should().BeFalse();
        }

        #endregion

        #region GetSiblings

        [TestMethod]
        public void GetSiblings_with_normal_container_returns_other_configured_containers_at_the_same_path()
        {
            //arrange
            var broker = new Data.Models.ScriptContainer() { ContainerUid = Guid.NewGuid(), DatabaseName = "SyndeoBroker", ScriptContainerPath = @"C:\Code\Syndeo\Database\Scripts" };
            var waste = new Data.Models.ScriptContainer() { ContainerUid = Guid.NewGuid(), DatabaseName = "SyndeoWaste", ScriptContainerPath = @"C:\Code\Syndeo\Database\Scripts" };
            var unrelated = new Data.Models.ScriptContainer() { ContainerUid = Guid.NewGuid(), DatabaseName = "OtherApp", ScriptContainerPath = @"C:\Code\Other\Database\Scripts" };
            _configuredContainers.Add(broker);
            _configuredContainers.Add(waste);
            _configuredContainers.Add(unrelated);
            var service = this.CreateService();

            //act
            var result = service.GetSiblings(broker);

            //assert
            result.Should().ContainSingle().Which.Should().Be(waste);
        }

        [TestMethod]
        public void GetSiblings_with_normal_container_that_has_no_siblings_returns_empty()
        {
            //arrange
            var broker = new Data.Models.ScriptContainer() { ContainerUid = Guid.NewGuid(), DatabaseName = "SyndeoBroker", ScriptContainerPath = @"C:\Code\Syndeo\Database\Scripts" };
            _configuredContainers.Add(broker);
            var service = this.CreateService();

            //act
            var result = service.GetSiblings(broker);

            //assert
            result.Should().BeEmpty();
        }

        [TestMethod]
        public void GetSiblings_with_transient_worktree_container_resolves_candidate_path_and_excludes_backing_container_by_uid()
        {
            //arrange
            var worktreeRoot = @"C:\Code\Syndeo\.claude\worktrees\script-apply-5fe6ef";
            var gitDirForWorktree = @"C:\Code\Syndeo\.git\worktrees\script-apply-5fe6ef";
            _mockFileSystem.AddFile(worktreeRoot + @"\.git", new System.IO.Abstractions.TestingHelpers.MockFileData("gitdir: " + gitDirForWorktree));
            _mockFileSystem.AddFile(gitDirForWorktree + @"\commondir", new System.IO.Abstractions.TestingHelpers.MockFileData(@"../.."));

            var brokerUid = Guid.NewGuid();
            var broker = new Data.Models.ScriptContainer() { ContainerUid = brokerUid, DatabaseName = "SyndeoBroker", ScriptContainerPath = @"C:\Code\Syndeo\Database\Scripts" };
            var waste = new Data.Models.ScriptContainer() { ContainerUid = Guid.NewGuid(), DatabaseName = "SyndeoWaste", ScriptContainerPath = @"C:\Code\Syndeo\Database\Scripts" };
            _configuredContainers.Add(broker);
            _configuredContainers.Add(waste);
            var service = this.CreateService();

            //transient worktree container: ContainerUid copied from the backing (broker) container, path is the worktree path
            var transientContainer = new Data.Models.ScriptContainer()
            {
                ContainerUid = brokerUid,
                DatabaseName = broker.DatabaseName,
                ScriptContainerPath = worktreeRoot + @"\Database\Scripts",
            };

            //act
            var result = service.GetSiblings(transientContainer);

            //assert
            result.Should().ContainSingle().Which.Should().Be(waste);
        }

        #endregion
    }
}
