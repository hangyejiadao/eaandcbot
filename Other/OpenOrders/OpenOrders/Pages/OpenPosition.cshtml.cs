using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace OpenOrders.Pages
{




    public class OpenPositionModel : PageModel
    {
        [BindProperty]
        public string Reason { get; set; }

        [BindProperty]
        public double Lot { get; set; }

        [BindProperty]
        public double StopLossPrice { get; set; }

        [BindProperty]
        public string News { get; set; }

        public string ResultMessage { get; set; }

        public void OnGet()
        {

        }

        public IActionResult OnPostBuy()
        {
            ResultMessage = $"已提交开多单：手数 {Lot}，止损 {StopLossPrice}";

            // 这里可以调用交易API
            // TradeService.Buy(...)

            return Page();
        }

        public IActionResult OnPostSell()
        {
            ResultMessage = $"已提交开空单：手数 {Lot}，止损 {StopLossPrice}";

            // TradeService.Sell(...)

            return Page();
        }
    }
}
