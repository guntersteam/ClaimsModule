using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClaimsModule.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DocumentStorageProvider : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Existing documents were all written by the local provider (the only one used before this column existed).
            // Rows already uploaded to Azure Blob must be updated to 'AzureBlob' by hand.
            migrationBuilder.AddColumn<string>(
                name: "StorageProvider",
                table: "ClaimDocuments",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "LocalFileSystem");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "StorageProvider",
                table: "ClaimDocuments");
        }
    }
}
