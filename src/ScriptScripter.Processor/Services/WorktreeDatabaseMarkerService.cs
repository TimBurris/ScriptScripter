using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ScriptScripter.Processor.Services
{
    /// <summary>
    /// Reads the marker DiffNinja writes (spec worktree-database-isolation). The format is DiffNinja's, so this
    /// reader mirrors <c>DiffNinja.Core.WorktreeMarker.Parse</c>: anything it cannot confirm reads as not isolated.
    /// It is a second reader rather than a shared one because DiffNinja.Core is netstandard2.0 and ScriptScripter
    /// is a packages.config .NET Framework solution that cannot reference it.
    /// </summary>
    public class WorktreeDatabaseMarkerService : Contracts.IWorktreeDatabaseMarkerService
    {
        private const string _markerFileName = ".worktree-db.json";

        private readonly System.IO.Abstractions.IFileSystem _fileSystem;

        public WorktreeDatabaseMarkerService(System.IO.Abstractions.IFileSystem fileSystem)
        {
            _fileSystem = fileSystem;
        }

        public Dto.WorktreeDatabaseMarker Read(string worktreeRoot)
        {
            if (string.IsNullOrWhiteSpace(worktreeRoot))
                return Dto.WorktreeDatabaseMarker.NotIsolated();

            var markerPath = _fileSystem.Path.Combine(worktreeRoot, _markerFileName);

            string json;
            try
            {
                if (!_fileSystem.File.Exists(markerPath))
                    return Dto.WorktreeDatabaseMarker.NotIsolated();
                json = _fileSystem.File.ReadAllText(markerPath);
            }
            catch (System.IO.IOException)
            {
                //note: a marker that is locked or vanishing mid-read is treated as absent; the shared database is the safe fallback
                return Dto.WorktreeDatabaseMarker.NotIsolated();
            }
            catch (UnauthorizedAccessException)
            {
                return Dto.WorktreeDatabaseMarker.NotIsolated();
            }

            Newtonsoft.Json.Linq.JObject root;
            try
            {
                root = Newtonsoft.Json.Linq.JObject.Parse(json);
            }
            catch (Newtonsoft.Json.JsonException)
            {
                return Dto.WorktreeDatabaseMarker.NotIsolated();
            }

            if (!string.Equals(StringAt(root, "state"), "isolated", StringComparison.Ordinal))
                return Dto.WorktreeDatabaseMarker.NotIsolated();

            var server = StringAt(root, "server");
            var entries = root["databases"] as Newtonsoft.Json.Linq.JArray;
            if (string.IsNullOrWhiteSpace(server) || entries == null || entries.Count == 0)
                return Dto.WorktreeDatabaseMarker.NotIsolated();

            var copies = new List<Dto.IsolatedDatabaseCopy>();
            foreach (var entry in entries)
            {
                var entryObject = entry as Newtonsoft.Json.Linq.JObject;
                if (entryObject == null)
                    return Dto.WorktreeDatabaseMarker.NotIsolated();

                var sourceName = StringAt(entryObject, "source");
                var databaseName = StringAt(entryObject, "database");
                //note: connectionStringName is not used here, but DiffNinja's own parser treats an entry without it as no marker,
                //so it is required here too - otherwise a hand-edited marker would read as isolated to one tool and not the other
                var connectionStringName = StringAt(entryObject, "connectionStringName");
                if (string.IsNullOrWhiteSpace(sourceName) || string.IsNullOrWhiteSpace(databaseName) || string.IsNullOrWhiteSpace(connectionStringName))
                    return Dto.WorktreeDatabaseMarker.NotIsolated();

                copies.Add(new Dto.IsolatedDatabaseCopy() { Source = sourceName, Database = databaseName });
            }

            return new Dto.WorktreeDatabaseMarker() { IsIsolated = true, Server = server, Databases = copies };
        }

        /// <summary>A string property's value, or null when it is missing or not a string (an object or number reads as absent rather than throwing).</summary>
        private static string StringAt(Newtonsoft.Json.Linq.JObject obj, string propertyName)
        {
            return (obj[propertyName] as Newtonsoft.Json.Linq.JValue)?.Value as string;
        }
    }
}
