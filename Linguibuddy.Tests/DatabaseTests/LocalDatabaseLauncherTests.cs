using FluentAssertions;
using Linguibuddy.Data;

namespace Linguibuddy.Tests.DatabaseTests;

public class LocalDatabaseLauncherTests
{
    [Fact]
    public void StartsPostgreSqlWhenTheLocalPortIsFree()
    {
        var port = FreePort();
        var storage = Path.Combine(Path.GetTempPath(), "linguibuddy-pg-" + Guid.NewGuid().ToString("N"));
        var connection =
            $"Host=127.0.0.1;Port={port};Database=linguibuddy;Username=linguibuddy;Password=linguibuddy";

        try
        {
            var started = LocalDatabaseLauncher.EnsurePostgreSql(connection, storage);
            LocalDatabaseLauncher.CanConnectPostgreSql(started).Should().BeTrue();
            LocalDatabaseLauncher.EnsurePostgreSql(connection, storage).Should().Be(started);
        }
        finally
        {
            StopPostgreSql(storage);
            if (Directory.Exists(storage))
                Directory.Delete(storage, true);
        }
    }

    [Fact]
    public void StartsMongoDbWhenTheLocalPortIsFree()
    {
        var port = FreePort();
        var storage = Path.Combine(Path.GetTempPath(), "linguibuddy-mongo-" + Guid.NewGuid().ToString("N"));
        var connection = $"mongodb://127.0.0.1:{port}";

        try
        {
            var started = LocalDatabaseLauncher.EnsureMongo(connection, storage);
            LocalDatabaseLauncher.CanConnectMongo(started).Should().BeTrue();
            LocalDatabaseLauncher.EnsureMongo(connection, storage).Should().Be(started);
        }
        finally
        {
            StopMongo(storage);
            if (Directory.Exists(storage))
                Directory.Delete(storage, true);
        }
    }

    [Fact]
    public void PreparesTheInstalledPostgreSqlAccount()
    {
        var port = FreePort();
        var serverStorage = Path.Combine(Path.GetTempPath(), "linguibuddy-pg-installed-" + Guid.NewGuid().ToString("N"));
        var appStorage = Path.Combine(Path.GetTempPath(), "linguibuddy-pg-app-" + Guid.NewGuid().ToString("N"));
        var data = Path.Combine(serverStorage, "data");
        var bin = "/usr/lib/postgresql/16/bin";
        var passwordFile = Path.Combine(serverStorage, "pw.txt");

        try
        {
            Directory.CreateDirectory(serverStorage);
            File.WriteAllText(passwordFile, "postgres");
            Run(bin, "initdb", $"-D \"{data}\" --username=postgres --pwfile=\"{passwordFile}\" --auth-host=scram-sha-256 --auth-local=scram-sha-256 --encoding=UTF8 --locale=C");
            Run(bin, "pg_ctl", $"-D \"{data}\" -l \"{Path.Combine(serverStorage, "postgres.log")}\" -o \"-p {port} -c listen_addresses=127.0.0.1 -k \\\"{data}\\\"\" -w start");

            var connection =
                $"Host=127.0.0.1;Port={port};Database=linguibuddy;Username=linguibuddy;Password=linguibuddy";
            var started = LocalDatabaseLauncher.EnsurePostgreSql(connection, appStorage);

            new Npgsql.NpgsqlConnectionStringBuilder(started).Port.Should().Be(port);
            LocalDatabaseLauncher.CanConnectPostgreSql(started).Should().BeTrue();

            using var connectionCheck = new Npgsql.NpgsqlConnection(started);
            connectionCheck.Open();
            using var create = new Npgsql.NpgsqlCommand("create table startup_probe(id int)", connectionCheck);
            create.ExecuteNonQuery();
        }
        finally
        {
            if (Directory.Exists(data))
                RunAllowFailure(bin, "pg_ctl", $"-D \"{data}\" -m fast -w stop");
            if (Directory.Exists(serverStorage))
                Directory.Delete(serverStorage, true);
            StopPostgreSql(appStorage);
            if (Directory.Exists(appStorage))
                Directory.Delete(appStorage, true);
        }
    }

    [Fact]
    public void StartsItsOwnPostgreSqlWhenTheConfiguredLoginIsRejected()
    {
        var occupied = FreePort();
        using var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, occupied);
        listener.Start();

        var storage = Path.Combine(Path.GetTempPath(), "linguibuddy-pg-busy-" + Guid.NewGuid().ToString("N"));
        var connection =
            $"Host=127.0.0.1;Port={occupied};Database=linguibuddy;Username=linguibuddy;Password=linguibuddy";

        try
        {
            var started = LocalDatabaseLauncher.EnsurePostgreSql(connection, storage);
            started.Should().NotContain($"Port={occupied}");
            LocalDatabaseLauncher.CanConnectPostgreSql(started).Should().BeTrue();
        }
        finally
        {
            listener.Stop();
            StopPostgreSql(storage);
            if (Directory.Exists(storage))
                Directory.Delete(storage, true);
        }
    }

    [Fact]
    public void StartsItsOwnMongoDbWhenTheConfiguredPortDoesNotAnswer()
    {
        var occupied = FreePort();
        using var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, occupied);
        listener.Start();

        var storage = Path.Combine(Path.GetTempPath(), "linguibuddy-mongo-busy-" + Guid.NewGuid().ToString("N"));
        var connection = $"mongodb://127.0.0.1:{occupied}";

        try
        {
            var started = LocalDatabaseLauncher.EnsureMongo(connection, storage);
            started.Should().NotBe(connection);
            LocalDatabaseLauncher.CanConnectMongo(started).Should().BeTrue();
        }
        finally
        {
            listener.Stop();
            StopMongo(storage);
            if (Directory.Exists(storage))
                Directory.Delete(storage, true);
        }
    }

    private static int FreePort()
    {
        var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static void StopPostgreSql(string storage)
    {
        var data = Path.Combine(storage, "postgres-data");
        var pgCtl = "/usr/lib/postgresql/16/bin/pg_ctl";
        if (!File.Exists(pgCtl) || !Directory.Exists(data))
            return;

        var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = pgCtl,
            Arguments = $"-D \"{data}\" -m fast -w stop",
            UseShellExecute = false,
            CreateNoWindow = true
        });
        process?.WaitForExit(15000);
    }

    private static void Run(string bin, string fileName, string arguments)
    {
        if (RunAllowFailure(bin, fileName, arguments) != 0)
            throw new InvalidOperationException($"{fileName} failed.");
    }

    private static int RunAllowFailure(string bin, string fileName, string arguments)
    {
        var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = Path.Combine(bin, fileName),
            Arguments = arguments,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true
        }) ?? throw new InvalidOperationException($"{fileName} could not be started.");

        var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit(25000);
        if (process.ExitCode != 0)
            Console.WriteLine(output);
        return process.ExitCode;
    }

    private static void StopMongo(string storage)
    {
        var pidFile = Path.Combine(storage, "mongo-data", "mongod.pid");
        if (!File.Exists(pidFile) || !int.TryParse(File.ReadAllText(pidFile).Trim(), out var pid))
            return;

        try
        {
            var process = System.Diagnostics.Process.GetProcessById(pid);
            process.Kill(true);
            process.WaitForExit(10000);
        }
        catch
        {
            // The test server may already have stopped.
        }
    }
}
