using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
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

string apiUrl = configuration["ApiSettings:Url"]
                ?? throw new Exception("API URL not found.");

string? token = configuration["ApiSettings:Token"];

if (string.IsNullOrWhiteSpace(token))
{
    throw new Exception("Bearer token not found.");
}

Console.WriteLine("Enter New Token: ");
string? t = Console.ReadLine();
if (!string.IsNullOrEmpty(t))
{
    token = t;
    Console.WriteLine("New Token added.");
}
else
{
    Console.WriteLine("Token not changed.");
}

string emailDomain =
    configuration["ApiSettings:EmailDomain"] ?? "gpa.com";

int timeoutSeconds = int.TryParse(
    configuration["ApiSettings:TimeoutSeconds"],
    out int timeout)
    ? timeout
    : 60;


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
// Get Users From Database
// =============================================

const string selectQuery = """
                           SELECT
                               Id,
                               FirstName,
                               LastName,
                               Mobile,
                               IdentityId
                           FROM [identity].Users AS u
                           WHERE u.Position = 'customer' AND u.Status = -1
                           """;

List<UserDto> users;

await using (var connection = new SqlConnection(connectionString))
{
    users = (await connection.QueryAsync<UserDto>(
        selectQuery)).ToList();
}

Console.WriteLine($"Total Users: {users.Count:N0}");
Console.WriteLine(new string('=', 80));


// =============================================
// Counters
// =============================================

int successCount = 0;
int failedCount = 0;
int skippedCount = 0;
int currentIndex = 0;


// =============================================
// Process Users
// =============================================


    foreach (UserDto user in users)
    {
        currentIndex++;

        string prefix = $"[{currentIndex}/{users.Count}] {user.Mobile}";

        bool apiSucceeded = false;

        try
        {
            if (string.IsNullOrWhiteSpace(user.Mobile))
            {
                throw new Exception("Mobile is empty.");
            }

            // -----------------------------------------
            // Check Current IdentityId
            // -----------------------------------------


            Guid? existingIdentityId = user.IdentityId;

            if (existingIdentityId != null)
            {
                skippedCount++;

                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine(
                    $"{prefix} - SKIPPED: Already has IdentityId.");

                Console.ResetColor();

                continue;
            }


            // -----------------------------------------
            // Create API Payload
            // -----------------------------------------

            var request = new CreateUserRequest
            {
                UserId = user.Id,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Mobile = user.Mobile,
                Email = $"{user.Mobile}@{emailDomain}",
            };


            // -----------------------------------------
            // Call POST API
            // -----------------------------------------

            using HttpResponseMessage response = await httpClient.PostAsJsonAsync(
                apiUrl,
                request);

            string responseBody =
                await response.Content.ReadAsStringAsync();


            // -----------------------------------------
            // Check HTTP Status
            // -----------------------------------------

            if (!response.IsSuccessStatusCode)
            {
                throw new Exception(
                    $"HTTP {(int)response.StatusCode} - " +
                    $"{response.StatusCode} - " + responseBody);
            }

            if (!Guid.TryParse(responseBody.Replace("\"", ""), out Guid identityId))
            {
                throw new Exception(@"IdentityId cannot parse to Guid from: " + responseBody);
            }

            apiSucceeded = true;


            // -----------------------------------------
            // Success
            // -----------------------------------------

            successCount++;

            Console.ForegroundColor = ConsoleColor.Green;

            // change order pro user Id corresponding IdentityId

            await using (var updateConnection = new SqlConnection(connectionString))
            {
                string updateQuery = """
                                     DELETE [identity].UserRoles WHERE UserId = @oldId

                                     UPDATE [identity].Users
                                     SET id = @newId
                                     WHERE id = @oldId
                                                                            
                                     INSERT INTO [identity].UserRoles
                                     (UserId,RoleId)
                                     VALUES( @newId, 3)

                                     UPDATE customers.CustomerMemberships
                                     SET UserId = @newId
                                     WHERE userid = @oldId
                                     """;
                await updateConnection.ExecuteAsync(updateQuery, new
                    {
                        oldId = user.Id,
                        newId = identityId
                    }
                );
            }


            Console.WriteLine($"{prefix} - SUCCESS");


            Console.ResetColor();
        }
        catch (Exception ex)
        {
            failedCount++;

            Console.ForegroundColor = ConsoleColor.Red;

            Console.WriteLine(
                $"{prefix} - FAILED - {ex.Message}");

            if (apiSucceeded)
            {
                Console.WriteLine("API succeeded. Local synchronization requires verification.");
            }

            Console.ResetColor();
        }
    }


// =============================================
// Final Report
// =============================================

Console.WriteLine(new string('=', 80));

Console.WriteLine("Migration Completed.");
Console.WriteLine($"Total   : {users.Count:N0}");

Console.ForegroundColor = ConsoleColor.Green;
Console.WriteLine($"Success : {successCount:N0}");

Console.ForegroundColor = ConsoleColor.Red;
Console.WriteLine($"Failed  : {failedCount:N0}");

Console.ForegroundColor = ConsoleColor.Yellow;
Console.WriteLine($"Skipped : {skippedCount:N0}");

Console.ResetColor();
