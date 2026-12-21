using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using MongoDB.Bson;
using MongoDB.Driver;
using Npgsql;

namespace Linguibuddy.Data;

/// <summary>
/// Starts a local PostgreSQL or MongoDB server when the app is configured to use one
/// and the configured server does not accept the connection. An already running
/// server that accepts the configured login is left alone.
/// </summary>
public static class LocalDatabaseLauncher
{
    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(25);

    public static string EnsurePostgreSql(string connectionString, string storageDirectory)
    {
        var settings = new NpgsqlConnectionStringBuilder(connectionString)
        {
            Timeout = 3
        };

        if (!IsLocalHost(settings.Host))
        {
            if (CanConnectPostgreSql(settings.ConnectionString))
                return settings.ConnectionString;

            throw new InvalidOperationException(
                $"PostgreSQL at {settings.Host}:{settings.Port} did not accept the connection.");
        }

        // A Windows install listens as postgres/postgres. Prepare that server before
        // the app login, so the first connection is not a rejected linguibuddy user.
        if (IsPortOpen(settings.Host ?? "127.0.0.1", settings.Port)
            && TryPrepareRunningPostgreSql(settings)
            && CanConnectPostgreSql(settings.ConnectionString))
            return settings.ConnectionString;

        if (CanConnectPostgreSql(settings.ConnectionString))
            return settings.ConnectionString;

        var savedPort = ReadPort(storageDirectory, "postgres-port.txt");
        if (savedPort is int runningPort)
        {
            var saved = WithPostgreSqlPort(settings, runningPort);
            if (CanConnectPostgreSql(AdminConnection(saved)))
            {
                EnsurePostgreSqlDatabase(saved);
                if (CanConnectPostgreSql(saved.ConnectionString))
                    return saved.ConnectionString;
            }
        }

        if (IsPostgreSqlRunning(storageDirectory))
            throw new InvalidOperationException(
                "The app PostgreSQL server is running, but it did not accept the connection. See postgres.log.");

        var port = IsPortOpen(settings.Host ?? "127.0.0.1", settings.Port)
            ? FreePort()
            : settings.Port;
        var local = WithPostgreSqlPort(settings, port);

        StartPostgreSql(local, storageDirectory);
        WaitUntil(() => CanConnectPostgreSql(AdminConnection(local)), "PostgreSQL");
        EnsurePostgreSqlDatabase(local);
        if (!CanConnectPostgreSql(local.ConnectionString))
            throw new InvalidOperationException("PostgreSQL started, but the linguibuddy database is unavailable.");

        WritePort(storageDirectory, "postgres-port.txt", port);
        return local.ConnectionString;
    }

    public static string EnsureMongo(string connectionString, string storageDirectory)
    {
        if (CanConnectMongo(connectionString))
            return connectionString;

        var url = MongoUrl.Create(connectionString);
        var server = url.Server ?? new MongoServerAddress("127.0.0.1", 27017);
        if (!IsLocalHost(server.Host))
            throw new InvalidOperationException($"MongoDB at {server} did not accept the connection.");

        var savedPort = ReadPort(storageDirectory, "mongo-port.txt");
        if (savedPort is int runningPort)
        {
            var saved = WithMongoPort(connectionString, server.Host, runningPort);
            if (CanConnectMongo(saved))
                return saved;
        }

        if (IsMongoRunning(storageDirectory))
            throw new InvalidOperationException(
                "The app MongoDB server is running, but it did not answer the ping. See mongo.log.");

        var port = IsPortOpen(server.Host, server.Port) ? FreePort() : server.Port;
        var local = WithMongoPort(connectionString, server.Host, port);
        StartMongo(port, storageDirectory);
        WaitUntil(() => CanConnectMongo(local), "MongoDB");
        WritePort(storageDirectory, "mongo-port.txt", port);
        return local;
    }

    public static bool CanConnectPostgreSql(string connectionString)
    {
        try
        {
            var settings = new NpgsqlConnectionStringBuilder(connectionString) { Timeout = 3 };
            using var connection = new NpgsqlConnection(settings.ConnectionString);
            connection.Open();
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool CanConnectMongo(string connectionString)
    {
        try
        {
            var settings = MongoClientSettings.FromConnectionString(connectionString);
            settings.ServerSelectionTimeout = TimeSpan.FromSeconds(3);
            var client = new MongoClient(settings);
            client.GetDatabase("admin").RunCommand<BsonDocument>(new BsonDocument("ping", 1));
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void StartPostgreSql(NpgsqlConnectionStringBuilder settings, string storageDirectory)
    {
        var bin = FindPostgreSqlBin()
                  ?? throw new InvalidOperationException(
                      "PostgreSQL is not running and pg_ctl was not found. Install PostgreSQL and make sure its bin folder is on PATH.");

        var data = Path.Combine(storageDirectory, "postgres-data");
        var log = Path.Combine(storageDirectory, "postgres.log");
        Directory.CreateDirectory(storageDirectory);

        if (!File.Exists(Path.Combine(data, "PG_VERSION")))
        {
            if (Directory.Exists(data))
                Directory.Delete(data, true);

            var passwordFile = Path.Combine(storageDirectory, "postgres-password.txt");
            File.WriteAllText(passwordFile, settings.Password ?? "");
            try
            {
                Run(bin, "initdb",
                    $"-D \"{data}\" --username=\"{settings.Username}\" --pwfile=\"{passwordFile}\" --auth-host=scram-sha-256 --auth-local=scram-sha-256 --encoding=UTF8 --locale=C",
                    StartTimeout);
            }
            finally
            {
                if (File.Exists(passwordFile))
                    File.Delete(passwordFile);
            }
        }

        var socket = OperatingSystem.IsWindows() ? "" : $" -k \"{data}\"";
        Run(bin, "pg_ctl",
            $"-D \"{data}\" -l \"{log}\" -o \"-p {settings.Port} -c listen_addresses=127.0.0.1{socket}\" -w start",
            StartTimeout);
    }

    private static void StartMongo(int port, string storageDirectory)
    {
        var mongod = FindMongo()
                     ?? throw new InvalidOperationException(
                         "MongoDB is not running and mongod was not found. Install MongoDB and make sure mongod is on PATH.");

        var data = Path.Combine(storageDirectory, "mongo-data");
        var log = Path.Combine(storageDirectory, "mongo.log");
        Directory.CreateDirectory(data);

        var pidFile = Path.Combine(data, "mongod.pid");
        var arguments = $"--dbpath \"{data}\" --bind_ip 127.0.0.1 --port {port} --logpath \"{log}\" --pidfilepath \"{pidFile}\"";
        if (!OperatingSystem.IsWindows())
            arguments += " --fork";

        var start = new ProcessStartInfo
        {
            FileName = mongod,
            Arguments = arguments,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = Process.Start(start)
                            ?? throw new InvalidOperationException("MongoDB could not be started.");

        if (OperatingSystem.IsWindows())
        {
            var deadline = DateTime.UtcNow + StartTimeout;
            while (!process.HasExited && DateTime.UtcNow < deadline && !File.Exists(pidFile))
                Thread.Sleep(200);

            if (process.HasExited)
                throw new InvalidOperationException($"MongoDB exited with code {process.ExitCode}. See {log}.");
            return;
        }

        if (!process.WaitForExit((int)StartTimeout.TotalMilliseconds))
            throw new InvalidOperationException("MongoDB did not finish starting.");

        if (process.ExitCode != 0)
            throw new InvalidOperationException($"MongoDB exited with code {process.ExitCode}. See {log}.");
    }

    private static bool TryPrepareRunningPostgreSql(NpgsqlConnectionStringBuilder settings)
    {
        foreach (var password in AdminPasswords(settings))
        {
            var admin = new NpgsqlConnectionStringBuilder(settings.ConnectionString)
            {
                Username = "postgres",
                Password = password,
                Database = "postgres",
                Timeout = 3
            };

            if (!CanConnectPostgreSql(admin.ConnectionString))
                continue;

            try
            {
                EnsureApplicationRole(admin, settings);
                EnsurePostgreSqlDatabase(settings, admin.ConnectionString);
                if (CanConnectPostgreSql(settings.ConnectionString))
                    return true;
            }
            catch
            {
                // The running server is not the local postgres account this app can prepare.
            }
        }

        if (CanConnectPostgreSql(AdminConnection(settings)))
        {
            EnsurePostgreSqlDatabase(settings);
            return CanConnectPostgreSql(settings.ConnectionString);
        }

        return false;
    }

    private static IEnumerable<string> AdminPasswords(NpgsqlConnectionStringBuilder settings)
    {
        var passwords = new List<string>();
        var configured = Environment.GetEnvironmentVariable("LINGUIBUDDY_POSTGRES_ADMIN_PASSWORD");
        if (!string.IsNullOrEmpty(configured))
            passwords.Add(configured);
        passwords.Add("postgres");
        if (!string.IsNullOrEmpty(settings.Password) && !passwords.Contains(settings.Password))
            passwords.Add(settings.Password);
        return passwords;
    }

    private static void EnsureApplicationRole(NpgsqlConnectionStringBuilder admin, NpgsqlConnectionStringBuilder settings)
    {
        var role = settings.Username;
        if (string.IsNullOrWhiteSpace(role) || !IsSafeIdentifier(role) || role == "postgres")
            return;

        var password = QuoteLiteral(settings.Password ?? "");
        using var connection = new NpgsqlConnection(admin.ConnectionString);
        connection.Open();

        using (var exists = new NpgsqlCommand("select 1 from pg_roles where rolname = @name", connection))
        {
            exists.Parameters.AddWithValue("name", role);
            var sql = exists.ExecuteScalar() == null
                ? $"CREATE ROLE \"{role}\" LOGIN PASSWORD {password}"
                : $"ALTER ROLE \"{role}\" LOGIN PASSWORD {password}";
            using var command = new NpgsqlCommand(sql, connection);
            command.ExecuteNonQuery();
        }
    }

    private static void EnsurePostgreSqlDatabase(NpgsqlConnectionStringBuilder settings, string? adminConnection = null)
    {
        var database = settings.Database;
        if (string.IsNullOrWhiteSpace(database) || !IsSafeIdentifier(database))
            return;

        using var connection = new NpgsqlConnection(adminConnection ?? AdminConnection(settings));
        connection.Open();

        using (var exists = new NpgsqlCommand("select 1 from pg_database where datname = @name", connection))
        {
            exists.Parameters.AddWithValue("name", database);
            if (exists.ExecuteScalar() != null)
                return;
        }

        var owner = settings.Username;
        var createSql = !string.IsNullOrWhiteSpace(owner) && IsSafeIdentifier(owner)
            ? $"CREATE DATABASE \"{database}\" OWNER \"{owner}\""
            : $"CREATE DATABASE \"{database}\"";
        using var create = new NpgsqlCommand(createSql, connection);
        create.ExecuteNonQuery();
    }

    private static string QuoteLiteral(string value) => "'" + value.Replace("'", "''") + "'";

    private static NpgsqlConnectionStringBuilder WithPostgreSqlPort(NpgsqlConnectionStringBuilder settings, int port) =>
        new(settings.ConnectionString)
        {
            Port = port,
            Timeout = 3
        };

    private static string WithMongoPort(string connectionString, string host, int port)
    {
        var builder = new MongoUrlBuilder(connectionString)
        {
            Server = new MongoServerAddress(host, port)
        };
        return builder.ToMongoUrl().ToString();
    }

    private static string AdminConnection(NpgsqlConnectionStringBuilder settings)
    {
        var admin = new NpgsqlConnectionStringBuilder(settings.ConnectionString)
        {
            Database = "postgres",
            Timeout = 3
        };
        return admin.ConnectionString;
    }

    private static bool IsPostgreSqlRunning(string storageDirectory)
    {
        var data = Path.Combine(storageDirectory, "postgres-data");
        var bin = FindPostgreSqlBin();
        if (bin == null || !File.Exists(Path.Combine(data, "PG_VERSION")))
            return false;

        return RunAllowFailure(bin, "pg_ctl", $"-D \"{data}\" status") == 0;
    }

    private static bool IsMongoRunning(string storageDirectory)
    {
        var pidFile = Path.Combine(storageDirectory, "mongo-data", "mongod.pid");
        if (!File.Exists(pidFile) || !int.TryParse(File.ReadAllText(pidFile).Trim(), out var pid))
            return false;

        try
        {
            var process = Process.GetProcessById(pid);
            return !process.HasExited;
        }
        catch
        {
            return false;
        }
    }

    private static string? FindPostgreSqlBin()
    {
        foreach (var directory in PostgreSqlBinDirectories())
        {
            var pgCtl = Path.Combine(directory, OperatingSystem.IsWindows() ? "pg_ctl.exe" : "pg_ctl");
            var initdb = Path.Combine(directory, OperatingSystem.IsWindows() ? "initdb.exe" : "initdb");
            if (File.Exists(pgCtl) && File.Exists(initdb))
                return directory;
        }

        return null;
    }

    private static IEnumerable<string> PostgreSqlBinDirectories()
    {
        foreach (var directory in PathDirectories())
            yield return directory;

        if (OperatingSystem.IsWindows())
        {
            foreach (var programFiles in ProgramFilesDirectories())
            {
                var root = Path.Combine(programFiles, "PostgreSQL");
                if (!Directory.Exists(root))
                    continue;

                foreach (var version in Directory.GetDirectories(root).OrderByDescending(path => path))
                    yield return Path.Combine(version, "bin");
            }
        }
        else if (Directory.Exists("/usr/lib/postgresql"))
        {
            foreach (var version in Directory.GetDirectories("/usr/lib/postgresql").OrderByDescending(path => path))
                yield return Path.Combine(version, "bin");
        }
    }

    private static string? FindMongo()
    {
        var fileName = OperatingSystem.IsWindows() ? "mongod.exe" : "mongod";
        foreach (var directory in PathDirectories())
        {
            var candidate = Path.Combine(directory, fileName);
            if (File.Exists(candidate))
                return candidate;
        }

        if (!OperatingSystem.IsWindows())
            return null;

        foreach (var programFiles in ProgramFilesDirectories())
        {
            var root = Path.Combine(programFiles, "MongoDB", "Server");
            if (!Directory.Exists(root))
                continue;

            foreach (var version in Directory.GetDirectories(root).OrderByDescending(path => path))
            {
                var candidate = Path.Combine(version, "bin", "mongod.exe");
                if (File.Exists(candidate))
                    return candidate;
            }
        }

        return null;
    }

    private static IEnumerable<string> ProgramFilesDirectories()
    {
        yield return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var x86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        if (!string.IsNullOrWhiteSpace(x86))
            yield return x86;
    }

    private static IEnumerable<string> PathDirectories()
    {
        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            yield return directory.Trim();
    }

    private static void Run(string binDirectory, string fileName, string arguments, TimeSpan timeout)
    {
        var output = RunProcess(binDirectory, fileName, arguments, timeout, out var exitCode);
        if (exitCode != 0)
            throw new InvalidOperationException($"{fileName} failed: {output}".Trim());
    }

    private static int RunAllowFailure(string binDirectory, string fileName, string arguments)
    {
        RunProcess(binDirectory, fileName, arguments, TimeSpan.FromSeconds(10), out var exitCode);
        return exitCode;
    }

    private static string RunProcess(string binDirectory, string fileName, string arguments, TimeSpan timeout, out int exitCode)
    {
        var executable = Path.Combine(binDirectory, OperatingSystem.IsWindows() ? fileName + ".exe" : fileName);
        var start = new ProcessStartInfo
        {
            FileName = executable,
            Arguments = arguments,
            WorkingDirectory = binDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true
        };
        start.Environment["PATH"] = binDirectory + Path.PathSeparator + (Environment.GetEnvironmentVariable("PATH") ?? "");

        using var process = Process.Start(start)
                            ?? throw new InvalidOperationException($"{fileName} could not be started.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit((int)timeout.TotalMilliseconds))
        {
            try { process.Kill(true); } catch { /* The server may already have exited. */ }
            throw new InvalidOperationException($"{fileName} timed out.");
        }

        exitCode = process.ExitCode;
        return stdout.GetAwaiter().GetResult() + stderr.GetAwaiter().GetResult();
    }

    private static void WaitUntil(Func<bool> ready, string name)
    {
        var deadline = DateTime.UtcNow + StartTimeout;
        while (DateTime.UtcNow < deadline)
        {
            if (ready())
                return;
            Thread.Sleep(250);
        }

        throw new InvalidOperationException($"{name} started, but it did not accept connections.");
    }

    private static bool IsPortOpen(string host, int port)
    {
        try
        {
            using var client = new TcpClient();
            return client.ConnectAsync(host, port).Wait(TimeSpan.FromSeconds(1));
        }
        catch
        {
            return false;
        }
    }

    private static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static int? ReadPort(string storageDirectory, string fileName)
    {
        var path = Path.Combine(storageDirectory, fileName);
        if (!File.Exists(path) || !int.TryParse(File.ReadAllText(path).Trim(), out var port))
            return null;
        return port;
    }

    private static void WritePort(string storageDirectory, string fileName, int port)
    {
        Directory.CreateDirectory(storageDirectory);
        File.WriteAllText(Path.Combine(storageDirectory, fileName), port.ToString());
    }

    private static bool IsLocalHost(string? host) =>
        string.IsNullOrWhiteSpace(host)
        || host is "127.0.0.1" or "localhost" or "::1";

    private static bool IsSafeIdentifier(string value) =>
        value.All(ch => char.IsLetterOrDigit(ch) || ch == '_');
}
