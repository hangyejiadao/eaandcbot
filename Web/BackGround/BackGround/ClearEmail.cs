using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using MimeKit;
using System;
using System.Net.Mail;
using System.Threading;

namespace QQMailCleaner
{
    public class ClearEmail
    {
        // ================= 配置区域 =================
        // IMAP 服务器地址 (QQ邮箱默认为 imap.qq.com)
        private const string MailServer = "imap.qq.com";
        private const int Port = 993;
        private const bool Ssl = true;

        // 【必须修改】请在此处填入你的QQ邮箱
        private const string Email = "sjhkihjgdf@qq.com";

        // 【必须修改】请在此处填入你的授权码 (注意：不是QQ密码)
        // 获取方式：邮箱设置 -> 账户 -> POP3/IMAP... -> 开启IMAP -> 生成授权码
        private const string Password = "upgeexvtmnyabcbj";

        // 清理规则：清理多少天前的邮件 (例如 30 表示只保留最近30天的邮件)
        private const int DaysToKeep = 7;

        // 检查间隔 (小时)
        private const int CheckIntervalHours = 24;
        // ===========================================


        public static void CleanMailbox()
        {
            var email = Email;
            var authCode = Password;

            using var client = new ImapClient();

            client.Connect("imap.qq.com", 993, true);
            client.Authenticate(email, authCode);

            // QQ 的根目录（Personal Namespace）
            var root = client.GetFolder(client.PersonalNamespaces[0]);

            Console.WriteLine("开始清空所有文件夹...");
            ClearFolderRecursive(root, batchSize: 200, sleepMsPerBatch: 300);

            client.Disconnect(true);
            Console.WriteLine("完成 ✅");
            //using (var client = new ImapClient())
            //{
            //    // 连接
            //    Console.WriteLine($"\n[{DateTime.Now}] 正在连接到服务器 {MailServer}...");
            //    // 忽略 SSL 证书验证错误 (仅在只有必要时开启，正式环境建议验证)
            //    // client.ServerCertificateValidationCallback = (s, c, h, e) => true;
            //    client.Connect(MailServer, Port, Ssl);

            //    // 登录
            //    Console.WriteLine($"正在登录 {Email}...");
            //    client.Authenticate(Email, Password);

            //    var folders = client.GetFolders(client.PersonalNamespaces[0]);

            //    foreach (var folder in folders)
            //    {

            //        ClearFolderRecursive(folder);



            //    }

            //    client.Disconnect(true);
            //}
        }


        static void ClearFolderRecursive(IMailFolder folder)
        {
            // 跳过不可 SELECT 的
            if (!folder.Attributes.HasFlag(FolderAttributes.NoSelect))
            {
                folder.Open(FolderAccess.ReadWrite);

                var uids = folder.Search(SearchQuery.All);
                foreach (var uid in uids)
                    folder.AddFlags(uid, MessageFlags.Deleted, true);

                folder.Expunge();
            }

            // 递归子文件夹
            foreach (var sub in folder.GetSubfolders(false))
            {
                ClearFolderRecursive(sub);
            }
        }



        static void ClearFolderRecursive(IMailFolder folder, int batchSize, int sleepMsPerBatch)
        {
            // 先处理当前 folder（如果可 SELECT）
            TryClearOneFolder(folder, batchSize, sleepMsPerBatch);

            // 再递归子文件夹
            foreach (var sub in SafeGetSubfolders(folder))
            {
                ClearFolderRecursive(sub, batchSize, sleepMsPerBatch);
            }
        }

        static IMailFolder[] SafeGetSubfolders(IMailFolder folder)
        {
            try
            {
                // false = 不订阅过滤；能拿全量
                return folder.GetSubfolders(false).ToArray();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[跳过-无法列子文件夹] {folder.FullName} - {ex.Message}");
                return Array.Empty<IMailFolder>();
            }
        }

        static void TryClearOneFolder(IMailFolder folder, int batchSize, int sleepMsPerBatch)
        {
            // 跳过 NOSELECT（目录节点，不能 SELECT）
            if (folder.Attributes.HasFlag(FolderAttributes.NoSelect))
            {
                // Console.WriteLine($"[跳过-NOSELECT] {folder.FullName}");
                return;
            }

            // 有些系统文件夹可能是只读
            // 先尝试 ReadWrite，不行再跳过
            try
            {
                if (!folder.IsOpen)
                    folder.Open(FolderAccess.ReadWrite);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[跳过-无法打开] {folder.FullName} - {ex.Message}");
                return;
            }

            UniqueId[] uids;
            try
            {
                uids = folder.Search(SearchQuery.All).ToArray();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[跳过-无法搜索] {folder.FullName} - {ex.Message}");
                return;
            }

            if (uids.Length == 0)
                return;

            Console.WriteLine($"[清理] {folder.FullName} - {uids.Length} 封");

            // 分批删（避免一次性 STORE 太多被 QQ 拒绝）
            foreach (var batch in uids.Chunk(batchSize))
            {
                try
                {
                    folder.AddFlags(batch, MessageFlags.Deleted, true);
                    folder.Expunge(); // 真删
                    Thread.Sleep(sleepMsPerBatch);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[批次失败] {folder.FullName} - {ex.Message}");
                    // 不中断，继续下一批
                }
            }
        }
    }
}
