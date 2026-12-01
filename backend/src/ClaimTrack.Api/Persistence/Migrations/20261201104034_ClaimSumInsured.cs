using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClaimTrack.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ClaimSumInsured : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "sum_insured",
                schema: "claims",
                table: "claims",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            // Existing claims take the sum insured of their policy.
            migrationBuilder.Sql(
                "UPDATE claims.claims c SET sum_insured = p.sum_insured FROM claims.policies p WHERE p.id = c.policy_id;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "sum_insured",
                schema: "claims",
                table: "claims");
        }
    }
}
