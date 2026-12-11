using AgentBridge.Persistence.EfCore;
using AgentBridge.Persistence.EfCore.Configuration;
using EFCoreLibrary.Maintenance.Abstractions;
using EFCoreLibrary.Maintenance.SqlServer.Options;
using EFCoreLibrary.Maintenance.SqlServer.Providers;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AgentBridge.Persistence.SqlServer;

/// <inheritdoc/>
internal class SqlServerDatabaseProvider : IAgentBridgeDatabaseProvider
{
    /// <inheritdoc/>
    public DatabaseProvider Provider => DatabaseProvider.SqlServer;

    /// <inheritdoc/>
    public void Configure(DbContextOptionsBuilder builder, DatabaseOptions options)
    {
        SqlConnectionStringBuilder connection = new(options.ConnectionString);
        // Maintenance supports single-subnet connections. Preserve the pre-8.0 default for existing configurations.
        if (!connection.ShouldSerialize(nameof(SqlConnectionStringBuilder.MultiSubnetFailover)))
        {
            connection.MultiSubnetFailover = false;
        }

        builder.UseSqlServer(connection.ConnectionString, provider => provider
            .MigrationsAssembly(AgentBridgeMigrationsAssemblies.SQLSERVER)
            .MigrationsHistoryTable(AgentBridgeMigrationsHistory.TABLE_NAME));
    }

    /// <inheritdoc/>
    public bool IsPrimaryKeyViolation(DbUpdateException error, string table, string constraint)
    {
        return false;
    }

    /// <inheritdoc/>
    public IDatabaseMaintenanceProvider<AgentBridgeContextKey> CreateMaintenance(IServiceProvider services, DatabaseBackupOptions backup)
    {
        IRelationalMigrationOperations<AgentBridgeContextKey> migrations = services.GetRequiredService<IRelationalMigrationOperations<AgentBridgeContextKey>>();
        IDatabaseCommands commands = services.GetRequiredService<IDatabaseCommands>();

        return new SqlServerMaintenanceProvider<AgentBridgeContextKey>(migrations, commands,
            new SqlServerMaintenanceOptions(backup.SqlServerBackupDirectory!, "AgentBridge"));
    }
}
