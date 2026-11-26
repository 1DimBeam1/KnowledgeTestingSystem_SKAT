using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KnowledgeTestingSystem.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class ReplaceSessionTypeWithBoolFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_variables_solutions_by_users_user_step_user_line_number_ord~",
                table: "variables_solutions_by_users");

            migrationBuilder.DropIndex(
                name: "IX_variables_solutions_by_programs_program_step_program_line_n~",
                table: "variables_solutions_by_programs");

            migrationBuilder.DropColumn(
                name: "session_type",
                table: "sessions");

            migrationBuilder.AddColumn<int>(
                name: "session_id",
                table: "variables_solutions_by_users",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "user_id",
                table: "variables_solutions_by_users",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "session_id",
                table: "variables_solutions_by_programs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "is_control_type",
                table: "sessions",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_training_type",
                table: "sessions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_variables_solutions_by_users_session_id_user_id_user_step_u~",
                table: "variables_solutions_by_users",
                columns: new[] { "session_id", "user_id", "user_step", "user_line_number", "order_number", "test_id", "var_name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_variables_solutions_by_users_user_id",
                table: "variables_solutions_by_users",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_variables_solutions_by_programs_session_id_program_step_pro~",
                table: "variables_solutions_by_programs",
                columns: new[] { "session_id", "program_step", "program_line_number", "order_number", "test_id", "var_name" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_variables_solutions_by_programs_sessions_session_id",
                table: "variables_solutions_by_programs",
                column: "session_id",
                principalTable: "sessions",
                principalColumn: "session_id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_variables_solutions_by_users_sessions_session_id",
                table: "variables_solutions_by_users",
                column: "session_id",
                principalTable: "sessions",
                principalColumn: "session_id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_variables_solutions_by_users_users_user_id",
                table: "variables_solutions_by_users",
                column: "user_id",
                principalTable: "users",
                principalColumn: "user_id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_variables_solutions_by_programs_sessions_session_id",
                table: "variables_solutions_by_programs");

            migrationBuilder.DropForeignKey(
                name: "FK_variables_solutions_by_users_sessions_session_id",
                table: "variables_solutions_by_users");

            migrationBuilder.DropForeignKey(
                name: "FK_variables_solutions_by_users_users_user_id",
                table: "variables_solutions_by_users");

            migrationBuilder.DropIndex(
                name: "IX_variables_solutions_by_users_session_id_user_id_user_step_u~",
                table: "variables_solutions_by_users");

            migrationBuilder.DropIndex(
                name: "IX_variables_solutions_by_users_user_id",
                table: "variables_solutions_by_users");

            migrationBuilder.DropIndex(
                name: "IX_variables_solutions_by_programs_session_id_program_step_pro~",
                table: "variables_solutions_by_programs");

            migrationBuilder.DropColumn(
                name: "session_id",
                table: "variables_solutions_by_users");

            migrationBuilder.DropColumn(
                name: "user_id",
                table: "variables_solutions_by_users");

            migrationBuilder.DropColumn(
                name: "session_id",
                table: "variables_solutions_by_programs");

            migrationBuilder.DropColumn(
                name: "is_control_type",
                table: "sessions");

            migrationBuilder.DropColumn(
                name: "is_training_type",
                table: "sessions");

            migrationBuilder.AddColumn<int>(
                name: "session_type",
                table: "sessions",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_variables_solutions_by_users_user_step_user_line_number_ord~",
                table: "variables_solutions_by_users",
                columns: new[] { "user_step", "user_line_number", "order_number", "test_id", "var_name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_variables_solutions_by_programs_program_step_program_line_n~",
                table: "variables_solutions_by_programs",
                columns: new[] { "program_step", "program_line_number", "order_number", "test_id", "var_name" },
                unique: true);
        }
    }
}
