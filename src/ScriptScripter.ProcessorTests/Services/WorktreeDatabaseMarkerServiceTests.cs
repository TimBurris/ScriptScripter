using Microsoft.VisualStudio.TestTools.UnitTesting;
using ScriptScripter.Processor.Services;
using System;
using System.Linq;
using FluentAssertions;

namespace ScriptScripter.Processor.Services.Tests
{
    [TestClass]
    public class WorktreeDatabaseMarkerServiceTests
    {
        private const string _worktreeRoot = @"C:\Code\NaviPay\.claude\worktrees\automated-testing-strategy-88144b";

        private System.IO.Abstractions.TestingHelpers.MockFileSystem _mockFileSystem;

        [TestInitialize]
        public void Init()
        {
            _mockFileSystem = new System.IO.Abstractions.TestingHelpers.MockFileSystem();
        }

        private Dto.WorktreeDatabaseMarker Act()
        {
            return new WorktreeDatabaseMarkerService(_mockFileSystem).Read(_worktreeRoot);
        }

        private void GivenMarker(string json)
        {
            _mockFileSystem.AddFile(_worktreeRoot + @"\.worktree-db.json", new System.IO.Abstractions.TestingHelpers.MockFileData(json));
        }

        [TestMethod]
        public void isolated_marker_lists_each_copy_with_its_source()
        {
            //arrange
            this.GivenMarker(@"{ ""state"": ""isolated"", ""server"": ""(local)"", ""databases"": [
                { ""source"": ""NaviPay"", ""database"": ""NaviPay-WT-automated-testing-strategy-88144b"", ""connectionStringName"": ""DefaultConnection"" } ] }");

            //act
            var result = this.Act();

            //assert
            result.IsIsolated.Should().BeTrue();
            result.Server.Should().Be("(local)");
            result.Databases.Should().ContainSingle();
            result.Databases.Single().Source.Should().Be("NaviPay");
            result.Databases.Single().Database.Should().Be("NaviPay-WT-automated-testing-strategy-88144b");
        }

        [TestMethod]
        public void no_marker_file_is_not_isolated()
        {
            this.Act().IsIsolated.Should().BeFalse();
        }

        [TestMethod]
        public void declined_marker_is_not_isolated()
        {
            //arrange
            this.GivenMarker(@"{ ""state"": ""declined"" }");

            //act + assert
            this.Act().IsIsolated.Should().BeFalse();
        }

        [TestMethod]
        public void malformed_marker_is_not_isolated()
        {
            //arrange - a half-written file must send ScriptScripter to the shared database, not to a database that may not exist
            this.GivenMarker(@"{ ""state"": ""isolated"", ""server"": ""(loc");

            //act + assert
            this.Act().IsIsolated.Should().BeFalse();
        }

        [TestMethod]
        public void isolated_marker_with_an_incomplete_entry_is_not_isolated()
        {
            //arrange
            this.GivenMarker(@"{ ""state"": ""isolated"", ""server"": ""(local)"", ""databases"": [ { ""source"": ""NaviPay"" } ] }");

            //act + assert
            this.Act().IsIsolated.Should().BeFalse();
        }

        [TestMethod]
        public void isolated_marker_without_a_server_is_not_isolated()
        {
            //arrange
            this.GivenMarker(@"{ ""state"": ""isolated"", ""databases"": [ { ""source"": ""NaviPay"", ""database"": ""NaviPay-WT-x"", ""connectionStringName"": ""DefaultConnection"" } ] }");

            //act + assert
            this.Act().IsIsolated.Should().BeFalse();
        }

        [TestMethod]
        public void isolated_marker_entry_without_a_connection_string_name_is_not_isolated()
        {
            //arrange - DiffNinja reads this as no marker, so ScriptScripter must too, or the two tools would target different databases
            this.GivenMarker(@"{ ""state"": ""isolated"", ""server"": ""(local)"", ""databases"": [ { ""source"": ""NaviPay"", ""database"": ""NaviPay-WT-x"" } ] }");

            //act + assert
            this.Act().IsIsolated.Should().BeFalse();
        }

        [TestMethod]
        public void marker_whose_state_is_not_a_string_is_not_isolated()
        {
            //arrange
            this.GivenMarker(@"{ ""state"": { ""isolated"": true } }");

            //act + assert
            this.Act().IsIsolated.Should().BeFalse();
        }
    }
}
