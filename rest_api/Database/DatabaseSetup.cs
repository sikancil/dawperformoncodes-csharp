using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace rest_api.Database;

public interface IDatabaseSetup
{
    Task InitializeAsync();
    Task ResetAsync();
    SqliteConnection GetConnection();
}

public class DatabaseSetup : IDatabaseSetup, IDisposable
{
    private readonly string _connectionString;
    private readonly ILogger<DatabaseSetup> _logger;
    private SqliteConnection? _connection;

    public DatabaseSetup(
        IOptions<DatabaseOptions> options,
        ILogger<DatabaseSetup> logger)
    {
        _connectionString = options.Value.ConnectionString;
        _logger = logger;
    }

    public async Task InitializeAsync()
    {
        // Ensure data directory exists
        var dbPath = _connectionString.Split(';')[0].Replace("Data Source=", "");
        var directory = Path.GetDirectoryName(dbPath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        _connection = new SqliteConnection(_connectionString);
        await _connection.OpenAsync();

        _logger.LogInformation("SQLite connected: {ConnectionString}", _connectionString);

        // Enable WAL mode for better performance
        var walCmd = _connection.CreateCommand();
        walCmd.CommandText = "PRAGMA journal_mode=WAL;";
        await walCmd.ExecuteNonQueryAsync();

        // Run migrations
        await RunMigrationsAsync();

        // Run seeders
        await RunSeedersAsync();

        _logger.LogInformation("Database setup complete!");
    }

    public async Task ResetAsync()
    {
        if (_connection == null)
        {
            throw new InvalidOperationException("Database connection not initialized. Call InitializeAsync first.");
        }

        _logger.LogInformation("Resetting database...");

        // Delete all data from products table
        var deleteProductsCmd = _connection.CreateCommand();
        deleteProductsCmd.CommandText = "DELETE FROM products";
        var deletedProducts = await deleteProductsCmd.ExecuteNonQueryAsync();
        _logger.LogInformation("Deleted {Count} products", deletedProducts);

        // Delete all data from categories table
        var deleteCategoriesCmd = _connection.CreateCommand();
        deleteCategoriesCmd.CommandText = "DELETE FROM categories";
        var deletedCategories = await deleteCategoriesCmd.ExecuteNonQueryAsync();
        _logger.LogInformation("Deleted {Count} categories", deletedCategories);

        // Re-run seeders to restore initial data
        await RunSeedersAsync();

        _logger.LogInformation("Database reset complete! Database restored to initial state.");
    }

    private async Task RunMigrationsAsync()
    {
        if (_connection == null)
        {
            throw new InvalidOperationException("Database connection not initialized. Call InitializeAsync first.");
        }

        // Check if migrations table exists
        var checkTableCmd = _connection.CreateCommand();
        checkTableCmd.CommandText = @"
            SELECT name FROM sqlite_master
            WHERE type='table' AND name='_migrations'";

        var needsMigration = true;
        using (var reader = await checkTableCmd.ExecuteReaderAsync())
        {
            if (await reader.ReadAsync())
            {
                needsMigration = false;
            }
        }

        if (!needsMigration)
        {
            _logger.LogInformation("Migrations already applied");
            return;
        }

        _logger.LogInformation("Running migrations...");

        // Create migrations table
        var createMigrationTableCmd = _connection.CreateCommand();
        createMigrationTableCmd.CommandText = @"
            CREATE TABLE _migrations (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                name TEXT UNIQUE,
                executed_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
            )";
        await createMigrationTableCmd.ExecuteNonQueryAsync();

        // Run migration files
        var migrationDir = Path.Combine(AppContext.BaseDirectory, "Database", "Migrations");
        if (Directory.Exists(migrationDir))
        {
            var files = Directory.GetFiles(migrationDir, "*.sql")
                .OrderBy(f => f);

            foreach (var file in files)
            {
                var migrationName = Path.GetFileNameWithoutExtension(file);
                _logger.LogInformation("Running migration: {MigrationName}", migrationName);

                var sql = await File.ReadAllTextAsync(file);

                var cmd = _connection.CreateCommand();
                cmd.CommandText = sql;
                await cmd.ExecuteNonQueryAsync();

                // Record migration with parameter
                var recordCmd = _connection.CreateCommand();
                recordCmd.CommandText = "INSERT OR IGNORE INTO _migrations (name) VALUES ($name)";
                var param = recordCmd.CreateParameter();
                param.ParameterName = "$name";
                param.Value = migrationName;
                recordCmd.Parameters.Add(param);
                await recordCmd.ExecuteNonQueryAsync();
            }
        }
    }

    private async Task RunSeedersAsync()
    {
        if (_connection == null)
        {
            throw new InvalidOperationException("Database connection not initialized. Call InitializeAsync first.");
        }

        // Check if seeders have run
        var checkDataCmd = _connection.CreateCommand();
        checkDataCmd.CommandText = "SELECT COUNT(*) FROM products";

        long count = 0;
        try
        {
            using (var reader = await checkDataCmd.ExecuteReaderAsync())
            {
                if (await reader.ReadAsync())
                {
                    count = reader.GetInt64(0);
                }
            }
        }
        catch
        {
            count = 0;
        }

        if (count > 0)
        {
            _logger.LogInformation("Seeders already applied");
            return;
        }

        _logger.LogInformation("Running seeders...");

        var seederDir = Path.Combine(AppContext.BaseDirectory, "Database", "Seeders");
        if (Directory.Exists(seederDir))
        {
            var files = Directory.GetFiles(seederDir, "*.sql")
                .OrderBy(f => f);

            foreach (var file in files)
            {
                var seederName = Path.GetFileNameWithoutExtension(file);
                _logger.LogInformation("Running seeder: {SeederName}", seederName);

                var sql = await File.ReadAllTextAsync(file);

                var cmd = _connection.CreateCommand();
                cmd.CommandText = sql;
                await cmd.ExecuteNonQueryAsync();
            }
        }
    }

    public SqliteConnection GetConnection()
    {
        // Always create a new connection to avoid thread safety issues
        // SQLite supports concurrent reads with separate connections
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        return conn;
    }

    public void Dispose()
    {
        // Each connection is created and disposed independently
        // No need to dispose a shared connection
    }
}

public class DatabaseOptions
{
    public const string SectionName = "Database";
    public string ConnectionString { get; set; } = "Data Source=./Database/data/restapi.db";
}
