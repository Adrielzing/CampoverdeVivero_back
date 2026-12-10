using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Campoverde.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OrderLocation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "latitude",
                table: "orders",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "longitude",
                table: "orders",
                type: "double precision",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "latitude",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "longitude",
                table: "orders");
        }
    }
}
