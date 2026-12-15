using System.Xml.Linq;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Web;

public interface IDataProtectionInitializer
{
    void Initialize();
}

internal static class DataProtectionConfiguration
{
    private const string ApplicationName = "DiplomaManagementSystem.Web";

    public static IServiceCollection AddPersistentDataProtection(
        this IServiceCollection services,
        IConfiguration configuration,
        IWebHostEnvironment environment)
    {
        string connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");

        if (!OperatingSystem.IsWindows() && !environment.IsDevelopment() && !environment.IsEnvironment("Testing"))
        {
            throw new InvalidOperationException("Production Data Protection requires Windows DPAPI.");
        }

        services.AddDbContext<DataProtectionKeyDbContext>(options => options.UseNpgsql(connectionString,
            postgres => postgres.MigrationsHistoryTable("__DataProtectionMigrationsHistory", "public")));
        IDataProtectionBuilder builder = services.AddDataProtection()
            .SetApplicationName(ApplicationName)
            .PersistKeysToDbContext<DataProtectionKeyDbContext>();

        if (OperatingSystem.IsWindows())
        {
            builder.ProtectKeysWithDpapi(protectToLocalMachine: true);
        }

        services.AddScoped<IDataProtectionInitializer, DataProtectionInitializer>();
        return services;
    }

    public static void VerifyProtection(IServiceProvider services)
    {
        using IServiceScope scope = services.CreateScope();
        scope.ServiceProvider.GetRequiredService<IDataProtectionInitializer>().Initialize();
    }
}

internal sealed class DataProtectionInitializer(
    DataProtectionKeyDbContext database,
    IKeyManager keyManager,
    IDataProtectionProvider provider) : IDataProtectionInitializer
{
    public void Initialize()
    {
        if (!database.Database.CanConnect())
        {
            throw new InvalidOperationException("The existing Data Protection database is unavailable.");
        }

        // Avoid acquiring the migration history lock when the key schema is already current.
        if (database.Database.GetPendingMigrations().Any())
        {
            database.Database.Migrate();
        }

        bool canRotateKeys = database.Database.SqlQueryRaw<bool>("""
            SELECT COALESCE(
                NOT current_setting('transaction_read_only')::boolean AND
                has_table_privilege(current_user, 'public."DataProtectionKeys"', 'INSERT') AND
                has_sequence_privilege(current_user,
                    pg_get_serial_sequence('public."DataProtectionKeys"', 'Id'), 'USAGE,UPDATE'),
                false) AS "Value"
            """).Single();
        if (!canRotateKeys)
        {
            throw new InvalidOperationException("The Data Protection database role cannot write or rotate keys.");
        }

        VerifyStoredKeys();

        IDataProtector protector = provider.CreateProtector("StartupKeyRingCheck");
        const string probe = "key-ring-check";
        if (protector.Unprotect(protector.Protect(probe)) != probe ||
            keyManager.GetAllKeys().Any(key => key.CreateEncryptor() is null))
        {
            throw new InvalidOperationException("The Data Protection key ring could not be verified.");
        }

        VerifyStoredKeys();
    }

    private void VerifyStoredKeys()
    {
        foreach (string xml in database.DataProtectionKeys.AsNoTracking().Select(key => key.Xml!).ToList())
        {
            XElement root = XElement.Parse(xml);
            if (root.Name == "revocation")
            {
                continue;
            }

            if (root.Name != "key")
            {
                throw new InvalidOperationException("The Data Protection key ring contains an invalid document.");
            }

            if (OperatingSystem.IsWindows())
            {
                XNamespace protection = "http://schemas.asp.net/2015/03/dataProtection";
                XElement[] secrets = root.Descendants(protection + "encryptedSecret").ToArray();
                string[] decryptor = ((string?)secrets.SingleOrDefault()?.Attribute("decryptorType") ?? "")
                    .Split(',', StringSplitOptions.TrimEntries);
                if (secrets.Length != 1 || decryptor.Length < 2 ||
                    decryptor[0] != "Microsoft.AspNetCore.DataProtection.XmlEncryption.DpapiXmlDecryptor" ||
                    decryptor[1] != "Microsoft.AspNetCore.DataProtection" ||
                    root.Descendants().Any(element => element.Name.LocalName == "masterKey"))
                {
                    throw new InvalidOperationException("Windows Data Protection keys must be encrypted with DPAPI.");
                }
            }
        }
    }
}
