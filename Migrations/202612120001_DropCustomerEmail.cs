using Microsoft.EntityFrameworkCore.Migrations;

namespace SampleStoreApi.Migrations;

public partial class DropCustomerEmail : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Email",
            table: "Users");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Email",
            table: "Users",
            type: "text",
            nullable: false,
            defaultValue: "");
    }
}
