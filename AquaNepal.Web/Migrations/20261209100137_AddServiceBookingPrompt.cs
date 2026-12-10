using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AquaNepal.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddServiceBookingPrompt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BookingPrompt",
                table: "Services",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            // The seeded catalogue is only written into an empty table, so existing
            // databases get their first prompts here. Admin edits are never overwritten:
            // each row is filled only while it is still empty.
            var prompts = new (string Slug, string Prompt)[]
            {
                ("aquarium-installation", "Tank size, the room or wall, freshwater, planted or reef, and your budget. A photo of the space helps."),
                ("aquarium-cleaning", "Tank size, when it was last cleaned, and what you see: algae, cloudy water or dirty glass."),
                ("aquarium-maintenance", "Tank size, how often you want visits, and what the tank is like now."),
                ("aquarium-repair", "What is wrong: leaking seal, cracked glass, filter, pump or light. A photo of the fault helps."),
                ("aquarium-consultation", "The space, your budget and what you want from the tank. No tank yet is fine."),
                ("fish-health-consultation", "Which fish, what you see, when it started, and any losses. A photo or video helps."),
                ("aquascaping", "Tank size and shape, stone, wood or plants you like, and a photo of a tank you admire."),
                ("custom-aquarium-projects", "The space, the size, your budget and the look you want. Photos of the room help.")
            };

            foreach (var (slug, prompt) in prompts)
            {
                migrationBuilder.Sql(
                    "UPDATE [Services] SET [BookingPrompt] = N'" + prompt.Replace("'", "''") +
                    "' WHERE [Slug] = N'" + slug + "' AND [BookingPrompt] IS NULL;");
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BookingPrompt",
                table: "Services");
        }
    }
}
