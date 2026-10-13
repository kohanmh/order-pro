using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1861

namespace OrderPro.Modules.Assistant.Infrastructure.Database.Migrations;

[Migration("20261013090000_AssistantParityModel")]
public partial class AssistantParityModel : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Conversations_UserId_Status",
            schema: "assistant",
            table: "Conversations");

        migrationBuilder.Sql(
            """
            UPDATE [assistant].[Conversations]
            SET CustomerId = '00000000-0000-0000-0000-000000000001'
            WHERE CustomerId IS NULL;
            """);

        migrationBuilder.AlterColumn<Guid>(
            name: "CustomerId",
            schema: "assistant",
            table: "Conversations",
            type: "uniqueidentifier",
            nullable: false,
            oldClrType: typeof(Guid),
            oldType: "uniqueidentifier",
            oldNullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "StoreId",
            schema: "assistant",
            table: "Conversations",
            type: "uniqueidentifier",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000001"));

        migrationBuilder.AddColumn<string>(
            name: "Summary",
            schema: "assistant",
            table: "Conversations",
            type: "nvarchar(max)",
            maxLength: 8000,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "SummaryThroughMessageId",
            schema: "assistant",
            table: "Conversations",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "ProcessingToken",
            schema: "assistant",
            table: "Conversations",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "ProcessingStartedAtUtc",
            schema: "assistant",
            table: "Conversations",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RequestId",
            schema: "assistant",
            table: "AgentTurns",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "RequestFingerprint",
            schema: "assistant",
            table: "AgentTurns",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<Guid>(
            name: "ProcessingToken",
            schema: "assistant",
            table: "AgentTurns",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ErrorCode",
            schema: "assistant",
            table: "AgentTurns",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ErrorMessage",
            schema: "assistant",
            table: "AgentTurns",
            type: "nvarchar(2000)",
            maxLength: 2000,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ErrorStatus",
            schema: "assistant",
            table: "AgentTurns",
            type: "int",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "RetryAfterSeconds",
            schema: "assistant",
            table: "AgentTurns",
            type: "int",
            nullable: true);

        migrationBuilder.Sql(
            """
            UPDATE t
            SET RequestId = REPLACE(CONVERT(nvarchar(36), t.Id), '-', ''),
                RequestFingerprint = CONVERT(nvarchar(64), HASHBYTES('SHA2_256', CONVERT(varbinary(max), t.UserText)), 2)
            FROM [assistant].[AgentTurns] AS t;
            """);

        migrationBuilder.AddColumn<Guid>(
            name: "TurnId",
            schema: "assistant",
            table: "Messages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ToolCallId",
            schema: "assistant",
            table: "Messages",
            type: "nvarchar(128)",
            maxLength: 128,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ToolName",
            schema: "assistant",
            table: "Messages",
            type: "nvarchar(128)",
            maxLength: 128,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ToolArgumentsJson",
            schema: "assistant",
            table: "Messages",
            type: "nvarchar(max)",
            maxLength: 8000,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ToolResultJson",
            schema: "assistant",
            table: "Messages",
            type: "nvarchar(max)",
            maxLength: 8000,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "CustomerId",
            schema: "assistant",
            table: "CustomerMemories",
            type: "uniqueidentifier",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000001"));

        migrationBuilder.AddColumn<Guid>(
            name: "StoreId",
            schema: "assistant",
            table: "CustomerMemories",
            type: "uniqueidentifier",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000001"));

        migrationBuilder.AddColumn<string>(
            name: "Category",
            schema: "assistant",
            table: "CustomerMemories",
            type: "nvarchar(32)",
            maxLength: 32,
            nullable: false,
            defaultValue: "PreferredBrand");

        migrationBuilder.AddColumn<string>(
            name: "ValueHash",
            schema: "assistant",
            table: "CustomerMemories",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<Guid>(
            name: "SourceTurnId",
            schema: "assistant",
            table: "CustomerMemories",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "ProposedByUserId",
            schema: "assistant",
            table: "CustomerMemories",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "ConfirmedByUserId",
            schema: "assistant",
            table: "CustomerMemories",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "RejectedByUserId",
            schema: "assistant",
            table: "CustomerMemories",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "ConfirmedAtUtc",
            schema: "assistant",
            table: "CustomerMemories",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "RejectedAtUtc",
            schema: "assistant",
            table: "CustomerMemories",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "ExpiresAtUtc",
            schema: "assistant",
            table: "CustomerMemories",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AlterColumn<string>(
            name: "Content",
            schema: "assistant",
            table: "CustomerMemories",
            type: "nvarchar(500)",
            maxLength: 500,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(2000)",
            oldMaxLength: 2000);

        migrationBuilder.Sql(
            """
            UPDATE m
            SET ValueHash = CONVERT(nvarchar(64), HASHBYTES('SHA2_256', CONVERT(varbinary(max), LOWER(m.Content))), 2),
                ProposedByUserId = m.UserId
            FROM [assistant].[CustomerMemories] AS m;
            """);

        migrationBuilder.CreateTable(
            name: "CheckoutPreviews",
            schema: "assistant",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CartId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CartFingerprint = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Token = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                PayloadJson = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: false),
                ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                ConsumedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CheckoutPreviews", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Conversations_UserId_CustomerId_StoreId_Status",
            schema: "assistant",
            table: "Conversations",
            columns: new[] { "UserId", "CustomerId", "StoreId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_Conversations_UserId_CustomerId_StoreId",
            schema: "assistant",
            table: "Conversations",
            columns: new[] { "UserId", "CustomerId", "StoreId" },
            unique: true,
            filter: "[Status] = 'Open'");

        migrationBuilder.CreateIndex(
            name: "IX_AgentTurns_ConversationId_RequestId",
            schema: "assistant",
            table: "AgentTurns",
            columns: new[] { "ConversationId", "RequestId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AgentTurns_Status_CreatedAtUtc",
            schema: "assistant",
            table: "AgentTurns",
            columns: new[] { "Status", "CreatedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_Messages_TurnId_ToolCallId",
            schema: "assistant",
            table: "Messages",
            columns: new[] { "TurnId", "ToolCallId" },
            unique: true,
            filter: "[ToolCallId] IS NOT NULL");

        migrationBuilder.DropIndex(
            name: "IX_CustomerMemories_UserId",
            schema: "assistant",
            table: "CustomerMemories");

        migrationBuilder.CreateIndex(
            name: "IX_CustomerMemories_CustomerId_StoreId_Category_ValueHash",
            schema: "assistant",
            table: "CustomerMemories",
            columns: new[] { "CustomerId", "StoreId", "Category", "ValueHash" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_CustomerMemories_CustomerId_StoreId_Status",
            schema: "assistant",
            table: "CustomerMemories",
            columns: new[] { "CustomerId", "StoreId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_CheckoutPreviews_Token",
            schema: "assistant",
            table: "CheckoutPreviews",
            column: "Token",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_CheckoutPreviews_CartId",
            schema: "assistant",
            table: "CheckoutPreviews",
            column: "CartId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "CheckoutPreviews", schema: "assistant");
    }
}
