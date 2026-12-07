using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Qadam.Migrations
{
    /// <inheritdoc />
    public partial class Phase03ArtificialIntelligence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Phase 03: AI. Бұрынғы (Phase 03-ке дейін логикасы болмаған) AiAnalyses/Recommendations жолдары Status = Expired (4) болып қалады —
            // олар ешқашан нақты AI нәтижесі ретінде көрсетілмейді. Жаңа FK (Recommendations.ResourceId) SQLite-та кестені қайта құрады: backup міндетті.
            migrationBuilder.DropIndex(
                name: "IX_Recommendations_UserId",
                table: "Recommendations");

            migrationBuilder.DropIndex(
                name: "IX_AiAnalyses_UserId",
                table: "AiAnalyses");

            migrationBuilder.AddColumn<DateTime>(
                name: "AiConsentAt",
                table: "UserProfiles",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AiConsentVersion",
                table: "UserProfiles",
                type: "TEXT",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BatchId",
                table: "Recommendations",
                type: "TEXT",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BatchSummary",
                table: "Recommendations",
                type: "TEXT",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CompletedAt",
                table: "Recommendations",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DismissedAt",
                table: "Recommendations",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "Recommendations",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InputHash",
                table: "Recommendations",
                type: "TEXT",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LearningGoal",
                table: "Recommendations",
                type: "TEXT",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Model",
                table: "Recommendations",
                type: "TEXT",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "OpenedAt",
                table: "Recommendations",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Priority",
                table: "Recommendations",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "PromptVersion",
                table: "Recommendations",
                type: "TEXT",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Provider",
                table: "Recommendations",
                type: "TEXT",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Purpose",
                table: "Recommendations",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ResourceId",
                table: "Recommendations",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "Recommendations",
                type: "INTEGER",
                nullable: false,
                defaultValue: 4);

            migrationBuilder.AddColumn<DateTime>(
                name: "CompletedAt",
                table: "AiAnalyses",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ErrorCategory",
                table: "AiAnalyses",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "InputHash",
                table: "AiAnalyses",
                type: "TEXT",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "InputTokens",
                table: "AiAnalyses",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Language",
                table: "AiAnalyses",
                type: "TEXT",
                maxLength: 10,
                nullable: false,
                defaultValue: "kk");

            migrationBuilder.AddColumn<string>(
                name: "Model",
                table: "AiAnalyses",
                type: "TEXT",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OutputTokens",
                table: "AiAnalyses",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PromptVersion",
                table: "AiAnalyses",
                type: "TEXT",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Provider",
                table: "AiAnalyses",
                type: "TEXT",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "AiAnalyses",
                type: "INTEGER",
                nullable: false,
                defaultValue: 4);

            migrationBuilder.AddColumn<int>(
                name: "TotalTokens",
                table: "AiAnalyses",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AiConversations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    UserId = table.Column<string>(type: "TEXT", nullable: false),
                    Title = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    LastMessageAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiConversations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AiConversations_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AiStudyPlans",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    UserId = table.Column<string>(type: "TEXT", nullable: false),
                    CourseId = table.Column<int>(type: "INTEGER", nullable: false),
                    MinutesPerDay = table.Column<int>(type: "INTEGER", nullable: false),
                    Title = table.Column<string>(type: "TEXT", maxLength: 180, nullable: false),
                    Summary = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    Provider = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    Model = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                    PromptVersion = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiStudyPlans", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AiStudyPlans_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AiStudyPlans_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AiUsageLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    UserId = table.Column<string>(type: "TEXT", nullable: false),
                    Feature = table.Column<int>(type: "INTEGER", nullable: false),
                    Provider = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    Model = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    ErrorCategory = table.Column<int>(type: "INTEGER", nullable: false),
                    CacheHit = table.Column<bool>(type: "INTEGER", nullable: false),
                    CountsTowardQuota = table.Column<bool>(type: "INTEGER", nullable: false),
                    ProviderAttempts = table.Column<int>(type: "INTEGER", nullable: false),
                    InputTokens = table.Column<int>(type: "INTEGER", nullable: true),
                    OutputTokens = table.Column<int>(type: "INTEGER", nullable: true),
                    TotalTokens = table.Column<int>(type: "INTEGER", nullable: true),
                    DurationMs = table.Column<int>(type: "INTEGER", nullable: true),
                    ProviderRequestId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    StartedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiUsageLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AiUsageLogs_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AiMessages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ConversationId = table.Column<int>(type: "INTEGER", nullable: false),
                    Role = table.Column<int>(type: "INTEGER", nullable: false),
                    Content = table.Column<string>(type: "TEXT", maxLength: 8000, nullable: false),
                    Model = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                    InputTokens = table.Column<int>(type: "INTEGER", nullable: true),
                    OutputTokens = table.Column<int>(type: "INTEGER", nullable: true),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiMessages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AiMessages_AiConversations_ConversationId",
                        column: x => x.ConversationId,
                        principalTable: "AiConversations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AiStudyPlanItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    StudyPlanId = table.Column<int>(type: "INTEGER", nullable: false),
                    Day = table.Column<int>(type: "INTEGER", nullable: false),
                    Title = table.Column<string>(type: "TEXT", maxLength: 180, nullable: false),
                    Goal = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    EstimatedMinutes = table.Column<int>(type: "INTEGER", nullable: false),
                    ResourceIds = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiStudyPlanItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AiStudyPlanItems_AiStudyPlans_StudyPlanId",
                        column: x => x.StudyPlanId,
                        principalTable: "AiStudyPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Recommendations_ResourceId",
                table: "Recommendations",
                column: "ResourceId");

            migrationBuilder.CreateIndex(
                name: "IX_Recommendations_UserId_InputHash",
                table: "Recommendations",
                columns: new[] { "UserId", "InputHash" });

            migrationBuilder.CreateIndex(
                name: "IX_Recommendations_UserId_Status",
                table: "Recommendations",
                columns: new[] { "UserId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_AiAnalyses_UserId_TestAttemptId",
                table: "AiAnalyses",
                columns: new[] { "UserId", "TestAttemptId" });

            migrationBuilder.CreateIndex(
                name: "UX_AiAnalyses_ActiveCacheKey",
                table: "AiAnalyses",
                columns: new[] { "UserId", "TestAttemptId", "InputHash" },
                unique: true,
                filter: "\"Status\" IN (0, 1)");

            migrationBuilder.CreateIndex(
                name: "IX_AiConversations_UserId_LastMessageAt",
                table: "AiConversations",
                columns: new[] { "UserId", "LastMessageAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AiMessages_ConversationId_CreatedAt",
                table: "AiMessages",
                columns: new[] { "ConversationId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AiStudyPlanItems_StudyPlanId_Day",
                table: "AiStudyPlanItems",
                columns: new[] { "StudyPlanId", "Day" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AiStudyPlans_CourseId",
                table: "AiStudyPlans",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "IX_AiStudyPlans_UserId_CourseId_IsActive",
                table: "AiStudyPlans",
                columns: new[] { "UserId", "CourseId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_AiUsageLogs_StartedAt",
                table: "AiUsageLogs",
                column: "StartedAt");

            migrationBuilder.CreateIndex(
                name: "IX_AiUsageLogs_Status_StartedAt",
                table: "AiUsageLogs",
                columns: new[] { "Status", "StartedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AiUsageLogs_UserId_StartedAt",
                table: "AiUsageLogs",
                columns: new[] { "UserId", "StartedAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_Recommendations_Resources_ResourceId",
                table: "Recommendations",
                column: "ResourceId",
                principalTable: "Resources",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Recommendations_Resources_ResourceId",
                table: "Recommendations");

            migrationBuilder.DropTable(
                name: "AiMessages");

            migrationBuilder.DropTable(
                name: "AiStudyPlanItems");

            migrationBuilder.DropTable(
                name: "AiUsageLogs");

            migrationBuilder.DropTable(
                name: "AiConversations");

            migrationBuilder.DropTable(
                name: "AiStudyPlans");

            migrationBuilder.DropIndex(
                name: "IX_Recommendations_ResourceId",
                table: "Recommendations");

            migrationBuilder.DropIndex(
                name: "IX_Recommendations_UserId_InputHash",
                table: "Recommendations");

            migrationBuilder.DropIndex(
                name: "IX_Recommendations_UserId_Status",
                table: "Recommendations");

            migrationBuilder.DropIndex(
                name: "IX_AiAnalyses_UserId_TestAttemptId",
                table: "AiAnalyses");

            migrationBuilder.DropIndex(
                name: "UX_AiAnalyses_ActiveCacheKey",
                table: "AiAnalyses");

            migrationBuilder.DropColumn(
                name: "AiConsentAt",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "AiConsentVersion",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "BatchId",
                table: "Recommendations");

            migrationBuilder.DropColumn(
                name: "BatchSummary",
                table: "Recommendations");

            migrationBuilder.DropColumn(
                name: "CompletedAt",
                table: "Recommendations");

            migrationBuilder.DropColumn(
                name: "DismissedAt",
                table: "Recommendations");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "Recommendations");

            migrationBuilder.DropColumn(
                name: "InputHash",
                table: "Recommendations");

            migrationBuilder.DropColumn(
                name: "LearningGoal",
                table: "Recommendations");

            migrationBuilder.DropColumn(
                name: "Model",
                table: "Recommendations");

            migrationBuilder.DropColumn(
                name: "OpenedAt",
                table: "Recommendations");

            migrationBuilder.DropColumn(
                name: "Priority",
                table: "Recommendations");

            migrationBuilder.DropColumn(
                name: "PromptVersion",
                table: "Recommendations");

            migrationBuilder.DropColumn(
                name: "Provider",
                table: "Recommendations");

            migrationBuilder.DropColumn(
                name: "Purpose",
                table: "Recommendations");

            migrationBuilder.DropColumn(
                name: "ResourceId",
                table: "Recommendations");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "Recommendations");

            migrationBuilder.DropColumn(
                name: "CompletedAt",
                table: "AiAnalyses");

            migrationBuilder.DropColumn(
                name: "ErrorCategory",
                table: "AiAnalyses");

            migrationBuilder.DropColumn(
                name: "InputHash",
                table: "AiAnalyses");

            migrationBuilder.DropColumn(
                name: "InputTokens",
                table: "AiAnalyses");

            migrationBuilder.DropColumn(
                name: "Language",
                table: "AiAnalyses");

            migrationBuilder.DropColumn(
                name: "Model",
                table: "AiAnalyses");

            migrationBuilder.DropColumn(
                name: "OutputTokens",
                table: "AiAnalyses");

            migrationBuilder.DropColumn(
                name: "PromptVersion",
                table: "AiAnalyses");

            migrationBuilder.DropColumn(
                name: "Provider",
                table: "AiAnalyses");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "AiAnalyses");

            migrationBuilder.DropColumn(
                name: "TotalTokens",
                table: "AiAnalyses");

            migrationBuilder.CreateIndex(
                name: "IX_Recommendations_UserId",
                table: "Recommendations",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AiAnalyses_UserId",
                table: "AiAnalyses",
                column: "UserId");
        }
    }
}
