using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Qadam.Migrations
{
    /// <inheritdoc />
    public partial class Phase01Hardening : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PassingPercentageSnapshot",
                table: "TestAttempts",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "QuestionsSnapshotJson",
                table: "TestAttempts",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "TestTitleSnapshot",
                table: "TestAttempts",
                type: "TEXT",
                maxLength: 180,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "TimeLimitMinutesSnapshot",
                table: "TestAttempts",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            // Бұрынғы attempt-тер үшін тест параметрлерін backfill жасау. Сұрақтар snapshot-ы жоқ аяқталмаған
            // ескі attempt-тер ("[]") TestService-те белсенді деп саналмайды және студент тестті қайта бастайды.
            migrationBuilder.Sql(@"UPDATE ""TestAttempts"" SET
                ""TestTitleSnapshot"" = (SELECT ""Title"" FROM ""Tests"" WHERE ""Tests"".""Id"" = ""TestAttempts"".""TestId""),
                ""PassingPercentageSnapshot"" = (SELECT ""PassingPercentage"" FROM ""Tests"" WHERE ""Tests"".""Id"" = ""TestAttempts"".""TestId""),
                ""TimeLimitMinutesSnapshot"" = (SELECT ""TimeLimitMinutes"" FROM ""Tests"" WHERE ""Tests"".""Id"" = ""TestAttempts"".""TestId""),
                ""QuestionsSnapshotJson"" = '[]';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PassingPercentageSnapshot",
                table: "TestAttempts");

            migrationBuilder.DropColumn(
                name: "QuestionsSnapshotJson",
                table: "TestAttempts");

            migrationBuilder.DropColumn(
                name: "TestTitleSnapshot",
                table: "TestAttempts");

            migrationBuilder.DropColumn(
                name: "TimeLimitMinutesSnapshot",
                table: "TestAttempts");
        }
    }
}
