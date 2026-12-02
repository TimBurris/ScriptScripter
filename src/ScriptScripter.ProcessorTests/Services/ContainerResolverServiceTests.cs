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
        private WorktreeDatabaseMarkerService _worktreeDatabaseMarkerService;

        //act input
        private List<Data.Models.ScriptContainer> _configuredContainers;

        [TestInitialize]
        public void Init()
        {
            _scriptContainerRepositoryMock = new Mock<Data.Contracts.IScriptContainerRepository>(MockBehavior.Strict);
            _mockFileSystem = new System.IO.Abstractions.TestingHelpers.MockFileSystem();
            _worktreeResolverService = new WorktreeResolverService(_mockFileSystem);
            _worktreeDatabaseMarkerService = new WorktreeDatabaseMarkerService(_mockFileSystem);

            _configuredContainers = new List<Data.Models.ScriptContainer>();
        }

        private ContainerResolverService CreateService()
        {
            _scriptContainerRepositoryMock.Setup(x => x.GetAll()).Returns(_configuredContainers);
            return new ContainerResolverService(_scriptContainerRepositoryMock.Object, _worktreeResolverService, _worktreeDatabaseMarkerService);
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

        #region Isolated worktrees

        private const string _naviPayWorktreeRoot = @"C:\Code\NaviPay\.claude\worktrees\automated-testing-strategy-88144b";

        private void GivenNaviPayWorktree(string markerJson)
        {
            var gitDir = @"C:\Code\NaviPay\.git\worktrees\automated-testing-strategy-88144b";
            _mockFileSystem.AddFile(_naviPayWorktreeRoot + @"\.git", new System.IO.Abstractions.TestingHelpers.MockFileData("gitdir: " + gitDir));
            _mockFileSystem.AddFile(gitDir + @"\commondir", new System.IO.Abstractions.TestingHelpers.MockFileData(@"../.."));
            if (markerJson != null)
                _mockFileSystem.AddFile(_naviPayWorktreeRoot + @"\.worktree-db.json", new System.IO.Abstractions.TestingHelpers.MockFileData(markerJson));
        }

        private const string _isolatedMarkerJson = @"{ ""state"": ""isolated"", ""server"": ""(local)"", ""databases"": [
            { ""source"": ""NaviPay"", ""database"": ""NaviPay-WT-automated-testing-strategy-88144b"", ""connectionStringName"": ""DefaultConnection"" } ] }";

        [TestMethod]
        public void BuildTransientWorktreeContainer_for_isolated_worktree_targets_the_copy()
        {
            //arrange
            this.GivenNaviPayWorktree(_isolatedMarkerJson);
            var navipay = new Data.Models.ScriptContainer() { ContainerUid = Guid.NewGuid(), DatabaseName = "NaviPay", ScriptContainerPath = @"C:\Code\NaviPay\Database\Scripts" };
            var service = this.CreateService();

            //act
            var result = service.BuildTransientWorktreeContainer(navipay, _naviPayWorktreeRoot + @"\Database\Scripts");

            //assert
            result.DatabaseName.Should().Be("NaviPay-WT-automated-testing-strategy-88144b", because: "the main database must not take a script the worktree has not merged");
            result.ContainerUid.Should().Be(navipay.ContainerUid);
            result.ScriptContainerPath.Should().Be(_naviPayWorktreeRoot + @"\Database\Scripts");
        }

        [TestMethod]
        public void BuildTransientWorktreeContainer_for_worktree_without_marker_keeps_the_registered_database()
        {
            //arrange
            this.GivenNaviPayWorktree(null);
            var navipay = new Data.Models.ScriptContainer() { ContainerUid = Guid.NewGuid(), DatabaseName = "NaviPay", ScriptContainerPath = @"C:\Code\NaviPay\Database\Scripts" };
            var service = this.CreateService();

            //act
            var result = service.BuildTransientWorktreeContainer(navipay, _naviPayWorktreeRoot + @"\Database\Scripts");

            //assert
            result.DatabaseName.Should().Be("NaviPay");
        }

        [TestMethod]
        public void BuildTransientWorktreeContainer_for_declined_worktree_keeps_the_registered_database()
        {
            //arrange
            this.GivenNaviPayWorktree(@"{ ""state"": ""declined"" }");
            var navipay = new Data.Models.ScriptContainer() { ContainerUid = Guid.NewGuid(), DatabaseName = "NaviPay", ScriptContainerPath = @"C:\Code\NaviPay\Database\Scripts" };
            var service = this.CreateService();

            //act
            var result = service.BuildTransientWorktreeContainer(navipay, _naviPayWorktreeRoot + @"\Database\Scripts");

            //assert
            result.DatabaseName.Should().Be("NaviPay");
        }

        [TestMethod]
        public void BuildTransientWorktreeContainer_leaves_a_database_the_marker_does_not_list_shared()
        {
            //arrange - NaviPayLogs is never copied, so a container for it must keep pointing at the shared database
            this.GivenNaviPayWorktree(_isolatedMarkerJson);
            var logs = new Data.Models.ScriptContainer() { ContainerUid = Guid.NewGuid(), DatabaseName = "NaviPayLogs", ScriptContainerPath = @"C:\Code\NaviPay\Database\Scripts" };
            var service = this.CreateService();

            //act
            var result = service.BuildTransientWorktreeContainer(logs, _naviPayWorktreeRoot + @"\Database\Scripts");

            //assert
            result.DatabaseName.Should().Be("NaviPayLogs");
        }

        [TestMethod]
        public void GetSiblings_for_isolated_worktree_returns_each_sibling_as_its_copy()
        {
            //arrange - a Syndeo-style two-tenant repo: the broker is open, the other tenant is the sibling
            var worktreeRoot = @"C:\Code\Syndeo\.claude\worktrees\script-apply-5fe6ef";
            var gitDir = @"C:\Code\Syndeo\.git\worktrees\script-apply-5fe6ef";
            _mockFileSystem.AddFile(worktreeRoot + @"\.git", new System.IO.Abstractions.TestingHelpers.MockFileData("gitdir: " + gitDir));
            _mockFileSystem.AddFile(gitDir + @"\commondir", new System.IO.Abstractions.TestingHelpers.MockFileData(@"../.."));
            _mockFileSystem.AddFile(worktreeRoot + @"\.worktree-db.json", new System.IO.Abstractions.TestingHelpers.MockFileData(@"{ ""state"": ""isolated"", ""server"": ""(local)"", ""databases"": [
                { ""source"": ""SyndeoBroker"", ""database"": ""SyndeoBroker-WT-script-apply-5fe6ef"", ""connectionStringName"": ""Broker"" },
                { ""source"": ""SyndeoWaste"", ""database"": ""SyndeoWaste-WT-script-apply-5fe6ef"", ""connectionStringName"": ""Waste"" } ] }"));

            var brokerUid = Guid.NewGuid();
            var wasteUid = Guid.NewGuid();
            _configuredContainers.Add(new Data.Models.ScriptContainer() { ContainerUid = brokerUid, DatabaseName = "SyndeoBroker", ScriptContainerPath = @"C:\Code\Syndeo\Database\Scripts" });
            _configuredContainers.Add(new Data.Models.ScriptContainer() { ContainerUid = wasteUid, DatabaseName = "SyndeoWaste", ScriptContainerPath = @"C:\Code\Syndeo\Database\Scripts" });
            var service = this.CreateService();

            var openContainer = new Data.Models.ScriptContainer()
            {
                ContainerUid = brokerUid,
                DatabaseName = "SyndeoBroker-WT-script-apply-5fe6ef",
                ScriptContainerPath = worktreeRoot + @"\Database\Scripts",
            };

            //act
            var result = service.GetSiblings(openContainer).ToList();

            //assert
            result.Should().ContainSingle();
            result[0].DatabaseName.Should().Be("SyndeoWaste-WT-script-apply-5fe6ef");
            result[0].ContainerUid.Should().Be(wasteUid);
            result[0].ScriptContainerPath.Should().Be(worktreeRoot + @"\Database\Scripts");
        }

        [TestMethod]
        public void GetSiblings_for_isolated_worktree_leaves_an_unlisted_sibling_shared()
        {
            //arrange - NaviPay is copied, NaviPayLogs is never copied; with NaviPay open, the Logs sibling keeps the shared database
            this.GivenNaviPayWorktree(_isolatedMarkerJson);
            var navipayUid = Guid.NewGuid();
            var logs = new Data.Models.ScriptContainer() { ContainerUid = Guid.NewGuid(), DatabaseName = "NaviPayLogs", ScriptContainerPath = @"C:\Code\NaviPay\Database\Scripts" };
            _configuredContainers.Add(new Data.Models.ScriptContainer() { ContainerUid = navipayUid, DatabaseName = "NaviPay", ScriptContainerPath = @"C:\Code\NaviPay\Database\Scripts" });
            _configuredContainers.Add(logs);
            var service = this.CreateService();

            var openContainer = new Data.Models.ScriptContainer()
            {
                ContainerUid = navipayUid,
                DatabaseName = "NaviPay-WT-automated-testing-strategy-88144b",
                ScriptContainerPath = _naviPayWorktreeRoot + @"\Database\Scripts",
            };

            //act
            var result = service.GetSiblings(openContainer).ToList();

            //assert
            result.Should().ContainSingle().Which.Should().BeSameAs(logs, because: "an unlisted database is shared, so it must stay the registered container");
        }

        #endregion
    }
}
