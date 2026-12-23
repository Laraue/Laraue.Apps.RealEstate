using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Laraue.Apps.RealEstate.DataAccess.Migrations
{
    /// <summary>
    /// Descriptions saved with HTML become plain text by the rules of <c>HtmlText.ToPlain</c>, which the crawler uses from
    /// now on: a saved flat is read again only when its price or area changes. They lose their tags, so the worker reads
    /// them again.
    /// </summary>
    public partial class CleanHtmlDescriptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                UPDATE advertisements AS a
                SET short_description = NULLIF(s9.t, ''),
                    text_tags = 0,
                    text_analyzed_at = NULL,
                    text_model_version = NULL
                FROM advertisements AS b
                CROSS JOIN LATERAL (SELECT regexp_replace(b.short_description, '<!--.*?-->', '', 'g') AS t) AS s1
                CROSS JOIN LATERAL (SELECT CASE
                    WHEN s1.t ~* '</?(p|div|ul|ol|li|h[1-6]|table|tr)\y[^>]*>' THEN regexp_replace(s1.t, '\s+', ' ', 'g')
                    ELSE s1.t END AS t) AS s2
                CROSS JOIN LATERAL (SELECT regexp_replace(s2.t, '<br\y[^>]*>', E'\n', 'gi') AS t) AS s3
                CROSS JOIN LATERAL (SELECT regexp_replace(s3.t, '<li\y[^>]*>', E'\n- ', 'gi') AS t) AS s4
                CROSS JOIN LATERAL (SELECT regexp_replace(
                    s4.t, '</?(p|div|ul|ol|li|h[1-6]|table|tr)\y[^>]*>', E'\n', 'gi') AS t) AS s5
                CROSS JOIN LATERAL (SELECT regexp_replace(s5.t, '</?[a-zA-Z][^>]*>', '', 'g') AS t) AS s6
                CROSS JOIN LATERAL (SELECT replace(replace(replace(replace(replace(
                    s6.t, '&nbsp;', ' '), '&quot;', '"'), '&lt;', '<'), '&gt;', '>'), '&amp;', '&') AS t) AS s7
                CROSS JOIN LATERAL (SELECT regexp_replace(
                    regexp_replace(s7.t, '[ \t' || chr(160) || ']+', ' ', 'g'), ' ?(\r?\n ?)+', E'\n', 'g') AS t) AS s8
                -- the last step hides phones that were split by tags, as the crawler does: 9 digits or more
                CROSS JOIN LATERAL (SELECT regexp_replace(
                    btrim(regexp_replace(s8.t, '(^|\n)-\s*\n', '\1- ', 'g'), E' \n\r\t'),
                    '\+?\d([ ()-]*\d){8,}', '[phone]', 'g') AS t) AS s9
                WHERE a.id = b.id AND b.short_description ~ '</?[a-zA-Z][^>]*>|<!--';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // the HTML is not kept
        }
    }
}
