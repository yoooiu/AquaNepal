using System.Net;
using System.Text;
using AquaNepal.Web.Models;

namespace AquaNepal.Web.Services;

/// <summary>
/// The HTML shell every confirmation uses. Email clients ignore external CSS
/// and many ignore style blocks, so the styling stays inline and deliberately
/// plain: a heading, the lines, and the shop's contact details.
/// </summary>
public static class EmailTemplates
{
    public static EmailMessage Build(SiteInfo site, string to, string subject, string heading, IEnumerable<string?> lines)
    {
        var content = lines.Where(line => line is not null).ToArray();
        var text = string.Join("\n", new[] { heading, string.Empty }.Concat(content)
            .Concat(new[] { string.Empty, Footer(site) }));

        var body = new StringBuilder();

        foreach (var line in content)
        {
            var encoded = WebUtility.HtmlEncode(line);

            body.Append(string.IsNullOrWhiteSpace(line)
                ? "<tr><td style=\"height:10px\"></td></tr>"
                : $"<tr><td style=\"padding:2px 0;color:#25353b;font-size:15px;line-height:1.6\">{encoded}</td></tr>");
        }

        var html = $$"""
            <!DOCTYPE html>
            <html lang="en">
            <body style="margin:0;padding:24px;background:#f1f6f7;font-family:Arial,Helvetica,sans-serif">
              <table role="presentation" cellpadding="0" cellspacing="0" width="100%" style="max-width:560px;margin:0 auto;background:#ffffff;border-radius:12px;overflow:hidden">
                <tr>
                  <td style="background:#0d2b33;padding:20px 24px;color:#ffffff;font-size:18px;font-weight:bold">
                    {{WebUtility.HtmlEncode(site.Name)}}
                  </td>
                </tr>
                <tr>
                  <td style="padding:24px 24px 8px">
                    <h1 style="margin:0 0 12px;font-size:20px;line-height:1.3;color:#0d2b33">
                      {{WebUtility.HtmlEncode(heading)}}
                    </h1>
                  </td>
                </tr>
                <tr>
                  <td style="padding:0 24px 24px">
                    <table role="presentation" cellpadding="0" cellspacing="0" width="100%">{{body}}</table>
                  </td>
                </tr>
                <tr>
                  <td style="padding:16px 24px 24px;border-top:1px solid #e3ecee;color:#5b7079;font-size:13px;line-height:1.6">
                    {{WebUtility.HtmlEncode(site.Name)}} · {{WebUtility.HtmlEncode(site.Address)}}<br />
                    Call {{WebUtility.HtmlEncode(site.Mobile)}} or reply to this message.
                  </td>
                </tr>
              </table>
            </body>
            </html>
            """;

        return new EmailMessage(to, subject, text, html);
    }

    private static string Footer(SiteInfo site) =>
        $"{site.Name} · {site.Address}\nCall {site.Mobile} or reply to this message.";
}
