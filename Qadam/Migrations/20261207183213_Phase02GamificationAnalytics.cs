using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Qadam.Migrations
{
    /// <inheritdoc />
    public partial class Phase02GamificationAnalytics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Phase 02: XP ledger (CourseId, бизнес-ереже бойынша UNIQUE), CourseCompletions, жетістік анықтамалығы өрістері,
            // leaderboard opt-in (әдепкі өшірулі) және есеп индекстері. Бар деректер сақталады; әдепкі мәндер нақты
            // бизнес-әдепкіге сәйкес (Level 1, белсенді жетістік, threshold 1). Ескерту: Phase 01-де XpEvents жазылмаған,
            // сондықтан (UserId, RuleCode, SourceId) UNIQUE индексі қайталанған жазбаларға соқтықпайды.
            migrationBuilder.DropIndex(
                name: "IX_XpEvents_UserId",
                table: "XpEvents");

            migrationBuilder.AddColumn<int>(
                name: "CourseId",
                table: "XpEvents",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AcknowledgedLevel",
                table: "UserProfiles",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "LeaderboardAlias",
                table: "UserProfiles",
                type: "TEXT",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "LeaderboardOptIn",
                table: "UserProfiles",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "SeenAt",
                table: "UserAchievements",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Category",
                table: "Achievements",
                type: "TEXT",
                maxLength: 40,
                nullable: false,
                defaultValue: "Learning");

            migrationBuilder.AddColumn<string>(
                name: "IconKey",
                table: "Achievements",
                type: "TEXT",
                maxLength: 40,
                nullable: false,
                defaultValue: "star");

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Achievements",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "SortOrder",
                table: "Achievements",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Threshold",
                table: "Achievements",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateTable(
                name: "CourseCompletions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CourseId = table.Column<int>(type: "INTEGER", nullable: false),
                    StudentId = table.Column<string>(type: "TEXT", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RequiredResourcesAtCompletion = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CourseCompletions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CourseCompletions_AspNetUsers_StudentId",
                        column: x => x.StudentId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CourseCompletions_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_XpEvents_CourseId_OccurredAt",
                table: "XpEvents",
                columns: new[] { "CourseId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_XpEvents_OccurredAt",
                table: "XpEvents",
                column: "OccurredAt");

            migrationBuilder.CreateIndex(
                name: "IX_XpEvents_UserId_OccurredAt",
                table: "XpEvents",
                columns: new[] { "UserId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_XpEvents_UserId_RuleCode_SourceId",
                table: "XpEvents",
                columns: new[] { "UserId", "RuleCode", "SourceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserAchievements_UserId_SeenAt",
                table: "UserAchievements",
                columns: new[] { "UserId", "SeenAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsEvents_EventType_OccurredAt",
                table: "AnalyticsEvents",
                columns: new[] { "EventType", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_CourseCompletions_CourseId_CompletedAt",
                table: "CourseCompletions",
                columns: new[] { "CourseId", "CompletedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_CourseCompletions_StudentId_CourseId",
                table: "CourseCompletions",
                columns: new[] { "StudentId", "CourseId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_XpEvents_Courses_CourseId",
                table: "XpEvents",
                column: "CourseId",
                principalTable: "Courses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_XpEvents_Courses_CourseId",
                table: "XpEvents");

            migrationBuilder.DropTable(
                name: "CourseCompletions");

            migrationBuilder.DropIndex(
                name: "IX_XpEvents_CourseId_OccurredAt",
                table: "XpEvents");

            migrationBuilder.DropIndex(
                name: "IX_XpEvents_OccurredAt",
                table: "XpEvents");

            migrationBuilder.DropIndex(
                name: "IX_XpEvents_UserId_OccurredAt",
                table: "XpEvents");

            migrationBuilder.DropIndex(
                name: "IX_XpEvents_UserId_RuleCode_SourceId",
                table: "XpEvents");

            migrationBuilder.DropIndex(
                name: "IX_UserAchievements_UserId_SeenAt",
                table: "UserAchievements");

            migrationBuilder.DropIndex(
                name: "IX_AnalyticsEvents_EventType_OccurredAt",
                table: "AnalyticsEvents");

            migrationBuilder.DropColumn(
                name: "CourseId",
                table: "XpEvents");

            migrationBuilder.DropColumn(
                name: "AcknowledgedLevel",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "LeaderboardAlias",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "LeaderboardOptIn",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "SeenAt",
                table: "UserAchievements");

            migrationBuilder.DropColumn(
                name: "Category",
                table: "Achievements");

            migrationBuilder.DropColumn(
                name: "IconKey",
                table: "Achievements");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Achievements");

            migrationBuilder.DropColumn(
                name: "SortOrder",
                table: "Achievements");

            migrationBuilder.DropColumn(
                name: "Threshold",
                table: "Achievements");

            migrationBuilder.CreateIndex(
                name: "IX_XpEvents_UserId",
                table: "XpEvents",
                column: "UserId");
        }
    }
}
