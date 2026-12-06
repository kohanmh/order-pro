
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using OrderPro.CreateUser;

// =============================================
// Configuration
// =============================================

IConfigurationRoot configuration = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json")
    .AddEnvironmentVariables()
    .Build();

string connectionString =
    configuration.GetConnectionString("DefaultConnection")
    ?? throw new Exception("Connection string not found.");

string apiUrl =
    configuration["ApiSettings:Url"]
    ?? throw new Exception("API URL not found.");

string? token = configuration["ApiSettings:Token"];

string emailDomain =
    configuration["ApiSettings:EmailDomain"] ?? "gpa.com";

int timeoutSeconds = int.TryParse(
    configuration["ApiSettings:TimeoutSeconds"],
    out int timeout) && timeout > 0
    ? timeout
    : 60;

// =============================================
// Read Token
// =============================================

Console.Write("Enter New Token (Enter to keep current): ");

string? newToken = Console.ReadLine();

if (!string.IsNullOrWhiteSpace(newToken))
{
    token = newToken.Trim();

    WriteMessage("New token added.", ConsoleColor.Green);
}
else
{
    WriteMessage("Token not changed.", ConsoleColor.Yellow);
}

if (string.IsNullOrWhiteSpace(token))
{
    WriteMessage("Bearer token not found.", ConsoleColor.Red);
    return;
}

if (token.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
{
    token = token[7..].Trim();
}

// =============================================
// Read Mobile Numbers
// =============================================

Console.WriteLine();
Console.WriteLine("Enter mobile numbers (comma separated):");
Console.WriteLine("Example: 09120000001,09120000002");

string? input = Console.ReadLine();

if (string.IsNullOrWhiteSpace(input))
{
    WriteMessage("No mobile numbers entered.", ConsoleColor.Red);
    return;
}

string[] mobiles = input
    .Split(
        [',', '،'],
        StringSplitOptions.RemoveEmptyEntries |
        StringSplitOptions.TrimEntries)
    .Distinct(StringComparer.Ordinal)
    .ToArray();

if (mobiles.Length == 0)
{
    WriteMessage("No mobile numbers found.", ConsoleColor.Red);
    return;
}

Console.WriteLine();
Console.WriteLine($"Total Mobile Numbers: {mobiles.Length:N0}");
Console.WriteLine(new string('=', 80));

// =============================================
// HttpClient
// =============================================

using var httpClient = new HttpClient();

httpClient.Timeout = TimeSpan.FromSeconds(timeoutSeconds);

httpClient.DefaultRequestHeaders.Authorization =
    new AuthenticationHeaderValue("Bearer", token);

httpClient.DefaultRequestHeaders.Accept.Add(
    new MediaTypeWithQualityHeaderValue("application/json"));

// =============================================
// SQL Query
// =============================================

const string selectQuery = """
    SELECT TOP 1 
        min(c.Id) AS Id,
        min(c.FirstName) AS FirstName,
        min(c.LastName) AS LastName,
        c.RegistrationNumber AS Mobile
    FROM customers.Customers AS c
    WHERE c.RegistrationNumber = @mobile
    GROUP BY c.RegistrationNumber
    """;

// =============================================
// Counters
// =============================================

int successCount = 0;
int failedCount = 0;
int skippedCount = 0;
int currentIndex = 0;

var failedMobiles = new List<string>();
var skippedMobiles = new List<string>();
var successMobiles = new List<string>();

// =============================================
// Process Mobile Numbers
// =============================================

foreach (string mobile in mobiles)
{
    currentIndex++;

    string prefix =
        $"[{currentIndex}/{mobiles.Length}] {mobile}";

    try
    {
        // -----------------------------------------
        // Validate Mobile
        // -----------------------------------------

        if (!Regex.IsMatch(mobile, @"^09[0-9]{9}$", RegexOptions.None,
                TimeSpan.FromMilliseconds(10)))
        {
            skippedCount++;
            skippedMobiles.Add(mobile);

            WriteMessage(
                $"{prefix} - SKIPPED: Invalid mobile number.",
                ConsoleColor.Yellow);

            continue;
        }

        // -----------------------------------------
        // Get Customer From Database
        // -----------------------------------------

        CustomerDto? customer;

        await using (var connection =
                     new SqlConnection(connectionString))
        {
            customer = await connection
                .QuerySingleOrDefaultAsync<CustomerDto>(
                    selectQuery,
                    new { mobile });
        }

        if (customer is null)
        {
            skippedCount++;
            skippedMobiles.Add(mobile);

            WriteMessage(
                $"{prefix} - SKIPPED: Customer not found.",
                ConsoleColor.Yellow);

            continue;
        }

        Console.WriteLine(
            $"{prefix} - Customer: " +
            $"{customer.FirstName} {customer.LastName}");

        // -----------------------------------------
        // Create API Payload
        // -----------------------------------------
        
        var request = new CreateUserRequest
        {
            Id = Guid.NewGuid(),
            FirstName = customer.FirstName,
            LastName = customer.LastName,
            Mobile = mobile,
            Email = $"{mobile}@{emailDomain}"
        };

        // -----------------------------------------
        // Create HTTP Request
        // -----------------------------------------

        using var httpRequest = new HttpRequestMessage(
            HttpMethod.Post,
            apiUrl);

        httpRequest.Content = JsonContent.Create(request);

        httpRequest.
            Headers.Add(
            "x-correlation-id",
            Guid.NewGuid().ToString());

        // -----------------------------------------
        // Call API
        // -----------------------------------------

        using HttpResponseMessage response =
            await httpClient.SendAsync(httpRequest);

        string responseBody =
            await response.Content.ReadAsStringAsync();

        // -----------------------------------------
        // Handle Conflict
        // -----------------------------------------

        if (response.StatusCode == HttpStatusCode.Conflict)
        {
            failedCount++;
            failedMobiles.Add(mobile);

            WriteMessage(
                $"{prefix} - FAILED: Conflict (409).",
                ConsoleColor.Red);

            Console.WriteLine($"Response: {responseBody}");

            continue;
        }

        // -----------------------------------------
        // Handle HTTP Errors
        // -----------------------------------------

        if (!response.IsSuccessStatusCode)
        {
            throw new Exception(
                $"HTTP {(int)response.StatusCode} - " +
                $"{response.StatusCode} - " +
                responseBody);
        }

        // -----------------------------------------
        // Success
        // -----------------------------------------

        successCount++;
        successMobiles.Add(mobile);
        
        WriteMessage(
            $"{prefix} - SUCCESS " +
            $"(HTTP {(int)response.StatusCode})",
            ConsoleColor.Green);

        if (!string.IsNullOrWhiteSpace(responseBody))
        {
            Console.WriteLine($"Response: {responseBody}");
        }
    }
    catch (SqlException ex)
    {
        failedCount++;
        failedMobiles.Add(mobile);

        WriteMessage(
            $"{prefix} - DATABASE ERROR: {ex.Message}",
            ConsoleColor.Red);
    }
    catch (HttpRequestException ex)
    {
        failedCount++;
        failedMobiles.Add(mobile);

        WriteMessage(
            $"{prefix} - HTTP ERROR: {ex.Message}",
            ConsoleColor.Red);
    }
    catch (TaskCanceledException)
    {
        failedCount++;
        failedMobiles.Add(mobile);

        WriteMessage(
            $"{prefix} - TIMEOUT: Verify user creation before retry.",
            ConsoleColor.Red);
    }
    catch (Exception ex)
    {
        failedCount++;
        failedMobiles.Add(mobile);

        WriteMessage(
            $"{prefix} - FAILED: {ex.Message}",
            ConsoleColor.Red);
    }
    finally
    {
        Console.WriteLine(new string('-', 80));
    }
}

// =============================================
// Final Report
// =============================================

Console.WriteLine();
Console.WriteLine(new string('=', 80));
Console.WriteLine("PROCESS COMPLETED");
Console.WriteLine(new string('=', 80));

Console.WriteLine($"Total   : {mobiles.Length:N0}");

WriteMessage(
    $"Success : {successCount:N0}",
    ConsoleColor.Green);

WriteMessage(
    $"Failed  : {failedCount:N0}",
    ConsoleColor.Red);

WriteMessage(
    $"Skipped : {skippedCount:N0}",
    ConsoleColor.Yellow);

// =============================================
// Failed Mobile Numbers
// =============================================

if (failedMobiles.Count > 0)
{
    Console.WriteLine();

    WriteMessage(
        "Failed Mobile Numbers:",
        ConsoleColor.Red);

    Console.WriteLine(string.Join(",", failedMobiles));
}

// =============================================
// Skipped Mobile Numbers
// =============================================

if (skippedMobiles.Count > 0)
{
    Console.WriteLine();

    WriteMessage(
        "Skipped Mobile Numbers:",
        ConsoleColor.Yellow);

    Console.WriteLine(string.Join(",", skippedMobiles));
}

// =============================================
// Successful Mobile Numbers
// =============================================

if (successMobiles.Count > 0)
{
    Console.WriteLine();

    WriteMessage(
        "Successful Mobile Numbers:",
        ConsoleColor.Green);

    Console.WriteLine(string.Join(",", successMobiles));
}

Console.WriteLine();
Console.WriteLine("Press Enter to exit...");
Console.ReadLine();

// =============================================
// Helper Methods
// =============================================

static void WriteMessage(string message, ConsoleColor color)
{
    Console.ForegroundColor = color;

    Console.WriteLine(message);

    Console.ResetColor();
}
