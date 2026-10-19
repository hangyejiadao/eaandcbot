using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using MimeKit;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Mail;
using System.Threading;

namespace QQMailCleaner
{
    /// <summary>
    /// 邮箱账号配置项，对应配置文件 Mailboxes 数组中的每个元素。
    /// </summary>
    public class MailboxAccount
    {
        /// <summary>
        /// QQ 邮箱地址。
        /// </summary>
        public string Email { get; set; } = string.Empty;

        /// <summary>
        /// IMAP 授权码（不是 QQ 密码）。
        /// </summary>
        public string AuthCode { get; set; } = string.Empty;
    }

    public class ClearEmail
    {
        // ================= 配置区域 =================
        // IMAP 服务器地址 (QQ邮箱默认为 imap.qq.com)
        private const string MailServer = "imap.qq.com";
        private const int Port = 993;
        private const bool Ssl = true;

        // 每批删除邮件数，避免一次性 STORE 太多被 QQ 拒绝
        private const int BatchSize = 200;

        // 每批之间的休眠毫秒数，用于限速
        private const int SleepMsPerBatch = 300;
        // ===========================================

        /// <summary>
        /// 从配置文件的 Mailboxes 数组中读取所有邮箱账号，并逐个清空邮箱。
        /// </summary>
        /// <param name="configuration">ASP.NET Core 配置根对象。</param>
        public static void CleanMailboxes(IConfiguration configuration)
        {
            var accounts = configuration.GetSection("Mailboxes").GetChildren()
                .Select(x => new MailboxAccount
                {
                    Email = x["Email"] ?? string.Empty,
                    AuthCode = x["AuthCode"] ?? string.Empty
                })
                .ToList();

            if (accounts.Count == 0)
            {
                Console.WriteLine("未在配置文件的 Mailboxes 中配置任何邮箱账号。");
                return;
            }

            foreach (var account in accounts)
            {
                if (string.IsNullOrWhiteSpace(account.Email) ||
                    string.IsNullOrWhiteSpace(account.AuthCode))
                {
                    Console.WriteLine("[跳过] 邮箱或授权码为空，无法清理。");
                    continue;
                }

                CleanOneMailbox(account.Email, account.AuthCode);
            }
        }

        /// <summary>
        /// 连接并清空指定邮箱的所有文件夹。
        /// </summary>
        /// <param name="email">QQ 邮箱地址。</param>
        /// <param name="authCode">IMAP 授权码，不是 QQ 密码。</param>
        public static void CleanOneMailbox(string email, string authCode)
        {
            using var client = new ImapClient();

            client.Connect(MailServer, Port, Ssl);
            client.Authenticate(email, authCode);

            // QQ 的根目录（Personal Namespace）
            var root = client.GetFolder(client.PersonalNamespaces[0]);

            Console.WriteLine($"[{email}] 开始清空所有文件夹...");
            ClearFolderRecursive(root, batchSize: BatchSize, sleepMsPerBatch: SleepMsPerBatch);

            client.Disconnect(true);
            Console.WriteLine($"[{email}] 完成 ✅");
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
