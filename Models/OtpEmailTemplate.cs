using System.Net;

namespace EmployeeManagement.Models;

internal sealed record OtpEmailTemplate(string Purpose, string PreviewAction, string Instruction, string Notice)
{
    public static readonly OtpEmailTemplate SignIn = new(
        "sign-in", "finish signing in", "sign in as",
        "If you didn't try to sign in, contact your administrator.");

    public static readonly OtpEmailTemplate PasswordReset = new(
        "password reset", "reset your password", "reset the password for",
        "If you didn't request a password reset, ignore this email. Your password hasn't changed.");

    public string Subject => $"Your Employee Management {Purpose} code";

    public string RenderText(string username, string code) => $"""
        Your {Purpose} code for {username} is {code}.

        Enter it on the verification page within {EmailOtp.LifetimeMinutes} minutes.

        Never share this code. {Notice}
        """;

    public string RenderHtml(string username, string code) => $$"""
        <!doctype html>
        <html lang="en">
        <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <meta name="x-apple-disable-message-reformatting">
            <title>{{Subject}}</title>
            <style>
                @media only screen and (max-width: 480px) {
                    .page { padding: 18px 10px !important; }
                    .brand { padding: 22px 18px !important; }
                    .content { padding: 26px 18px !important; }
                    .heading { font-size: 25px !important; line-height: 32px !important; }
                    .digits { font-size: 34px !important; letter-spacing: 5px !important; padding-left: 5px !important; }
                }
            </style>
        </head>
        <body style="margin:0;padding:0;background-color:#eef2fa;font-family:'Segoe UI',Arial,sans-serif;">
            <div style="display:none;max-height:0;overflow:hidden;mso-hide:all;">
                Use your one-time code to {{PreviewAction}}. It expires in {{EmailOtp.LifetimeMinutes}} minutes.
            </div>
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" bgcolor="#eef2fa">
                <tr><td class="page" align="center" style="padding:40px 16px;">
                    <!--[if mso]><table role="presentation" width="540" align="center"><tr><td><![endif]-->
                    <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" bgcolor="#ffffff"
                           style="max-width:540px;border-radius:22px;box-shadow:0 10px 36px #dce3f2;">
                        <tr>
                            <td class="brand" bgcolor="#162650" style="padding:26px 36px;border-radius:22px 22px 0 0;
                                background-image:repeating-radial-gradient(circle at 104% 145%,transparent 0,transparent 13px,rgba(177,201,255,.18) 14px,transparent 15px),linear-gradient(110deg,#102040 15%,#213b8d 65%,#6246cd);">
                                <table role="presentation" cellpadding="0" cellspacing="0" border="0">
                                    <tr>
                                        <td width="42" height="42" align="center" bgcolor="#ffffff" aria-hidden="true"
                                            style="border-radius:13px;font:bold 17px Arial,sans-serif;color:#3451c4;letter-spacing:-1px;">EM</td>
                                        <td style="padding-left:12px;font:bold 17px/22px 'Segoe UI',Arial,sans-serif;color:#ffffff;">
                                            Employee <span style="color:#c1d4ff;">Management</span>
                                        </td>
                                    </tr>
                                </table>
                            </td>
                        </tr>
                        <tr>
                            <td class="content" style="padding:34px 36px 30px;font-family:'Segoe UI',Arial,sans-serif;color:#162340;">
                                <h1 class="heading" style="margin:0 0 10px;font-size:30px;line-height:38px;letter-spacing:-.8px;">Your {{Purpose}} code</h1>
                                <p style="margin:0 0 24px;font-size:16px;line-height:25px;color:#495772;">
                                    Enter this code on the verification page to {{Instruction}}
                                    <strong style="color:#263960;overflow-wrap:anywhere;word-break:break-word;">{{WebUtility.HtmlEncode(username)}}</strong>.
                                </p>
                                <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0"
                                       bgcolor="#f0f4ff" style="border:1px solid #d5dfff;border-radius:16px;">
                                    <tr>
                                        <td align="center" style="padding:20px 0 22px;">
                                            <div class="digits" dir="ltr" style="color:#2849ba;font:bold 46px/58px Consolas,'Courier New',monospace;letter-spacing:9px;padding-left:9px;white-space:nowrap;">{{WebUtility.HtmlEncode(code)}}</div>
                                            <p style="margin:5px 0 0;font:14px/21px 'Segoe UI',Arial,sans-serif;color:#445783;">
                                                Expires in <strong>{{EmailOtp.LifetimeMinutes}} minutes</strong>
                                            </p>
                                        </td>
                                    </tr>
                                </table>
                                <p style="margin:26px 0 0;padding-top:20px;border-top:1px solid #e4e9f2;font-size:14px;line-height:22px;color:#52627e;">
                                    <strong style="color:#253858;">Never share this code.</strong>
                                    {{Notice}}
                                </p>
                            </td>
                        </tr>
                    </table>
                    <!--[if mso]></td></tr></table><![endif]-->
                </td></tr>
            </table>
        </body>
        </html>
        """;
}
