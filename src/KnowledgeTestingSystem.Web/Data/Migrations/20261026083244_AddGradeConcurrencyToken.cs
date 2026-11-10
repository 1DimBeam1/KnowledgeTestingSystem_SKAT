using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KnowledgeTestingSystem.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddGradeConcurrencyToken : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "concurrency_token",
                table: "grades",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "concurrency_token",
                table: "grades");
        }
    }
}
