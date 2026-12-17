using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VetKlinik.Data.Migrations
{
    /// <inheritdoc />
    public partial class ApiAnahtarlari : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ApiAnahtarlari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    KullaniciId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Ad = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Ozet = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Onek = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    OlusturmaTarihi = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SonKullanim = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IptalEdildiMi = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApiAnahtarlari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApiAnahtarlari_AspNetUsers_KullaniciId",
                        column: x => x.KullaniciId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ApiAnahtarlari_KullaniciId",
                table: "ApiAnahtarlari",
                column: "KullaniciId");

            migrationBuilder.CreateIndex(
                name: "IX_ApiAnahtarlari_Ozet",
                table: "ApiAnahtarlari",
                column: "Ozet",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ApiAnahtarlari");
        }
    }
}
