using System.Configuration;
using System.IO;
using System.Net;
using System.Net.Mail;
using System.Text;
using System.Threading.Tasks;
using System.Web.Hosting;

namespace TryLog.Service
{
    /// <summary>
    /// 寄出驗證信、重設密碼信。
    /// 沒填 SMTP 帳密時信會存到 App_Data/mail，本機不用真的寄信也能測。
    /// </summary>
    public class EmailSender
    {
        private readonly string host = ConfigurationManager.AppSettings["Smtp:Host"];
        private readonly string port = ConfigurationManager.AppSettings["Smtp:Port"];
        private readonly string user = ConfigurationManager.AppSettings["Smtp:User"];
        private readonly string password = ConfigurationManager.AppSettings["Smtp:Password"];
        private readonly string from = ConfigurationManager.AppSettings["Smtp:From"];

        /// <summary>沒填 SMTP 帳號或密碼時為 true，信會存成檔案而不是真的寄出。</summary>
        public bool UsesPickupFolder
        {
            get { return string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(password); }
        }

        /// <summary>寄出一封 HTML 信；內文裡使用者輸入的部分要由呼叫的人先做 HtmlEncode。</summary>
        public async Task SendAsync(string to, string subject, string htmlBody)
        {
            string sender = string.IsNullOrWhiteSpace(from) ? (string.IsNullOrWhiteSpace(user) ? "no-reply@trylog.local" : user) : from;

            using (var message = new MailMessage())
            {
                message.From = new MailAddress(sender, "TryLog");
                message.To.Add(to);
                message.Subject = subject;
                message.SubjectEncoding = Encoding.UTF8;
                message.Body = htmlBody;
                message.BodyEncoding = Encoding.UTF8;
                message.IsBodyHtml = true;

                using (var client = CreateClient())
                {
                    await client.SendMailAsync(message);
                }
            }
        }

        private SmtpClient CreateClient()
        {
            if (UsesPickupFolder)
            {
                string folder = HostingEnvironment.MapPath("~/App_Data/mail");
                Directory.CreateDirectory(folder);
                return new SmtpClient
                {
                    DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory,
                    PickupDirectoryLocation = folder
                };
            }

            int portNumber;
            if (!int.TryParse(port, out portNumber))
            {
                portNumber = 587;
            }

            // 不開 SSL 的話 Gmail 會拒絕登入，帳密也會明文傳送
            return new SmtpClient(string.IsNullOrWhiteSpace(host) ? "smtp.gmail.com" : host, portNumber)
            {
                EnableSsl = true,
                DeliveryMethod = SmtpDeliveryMethod.Network,
                UseDefaultCredentials = false,
                Credentials = new NetworkCredential(user, password)
            };
        }
    }
}
