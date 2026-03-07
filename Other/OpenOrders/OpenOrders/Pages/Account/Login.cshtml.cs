 
namespace OpenOrders.Pages.Account
{
    using Microsoft.AspNetCore.Mvc;
    using Microsoft.AspNetCore.Mvc.RazorPages;

    public class LoginModel : PageModel
    {
        [BindProperty]
        public string UserName { get; set; }

        [BindProperty]
        public string Password { get; set; }

        public string ErrorMessage { get; set; }

        public void OnGet()
        {

        }

        public IActionResult OnPost()
        {
            // 示例验证
            if (UserName == "admin" && Password == "Hangye1993!")
            {
                return RedirectToPage("/OpenPosition");
            }

            ErrorMessage = "用户名或密码错误";
            return Page();
        }
    }
}
