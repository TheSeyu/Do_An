using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using RestaurantOrder.Data;
using RestaurantOrder.Models;

namespace RestaurantOrder.Pages.Cashier;

/// <summary>
/// Lịch sử đơn theo ngày (tính theo lúc khách đặt). Mặc định là hôm nay nên mỗi ngày mới
/// tự bắt đầu trống; chọn ngày khác để xem lại. Thu ngân và Quản lý (chính sách "CashierOnly").
/// </summary>
public class OrdersModel : PageModel
{
    private readonly AppDbContext _db;

    public OrdersModel(AppDbContext db) => _db = db;

    [BindProperty(SupportsGet = true)] public DateTime? Date { get; set; }
    [BindProperty(SupportsGet = true)] public OrderStatus? Status { get; set; }
    /// <summary>Tìm theo mã đơn hoặc tên bàn.</summary>
    [BindProperty(SupportsGet = true)] public string? Q { get; set; }

    public DateTime Day => Date!.Value;
    public bool IsToday => Day == DateTime.Today;

    /// <summary>Đơn đã lọc để hiện trong bảng, mới nhất lên trước.</summary>
    public List<Models.Order> Orders { get; private set; } = new();
    public int TotalOrders { get; private set; }
    public Dictionary<OrderStatus, int> CountByStatus { get; private set; } = new();
    public decimal PaidAmount { get; private set; }

    public int Count(OrderStatus s) => CountByStatus.GetValueOrDefault(s);

    public async Task OnGetAsync()
    {
        Date = (Date ?? DateTime.Today).Date;
        Q = string.IsNullOrWhiteSpace(Q) ? null : Q.Trim();
        var next = Day.AddDays(1);

        var all = await _db.Orders.AsNoTracking()
            .Where(o => o.CreatedAt >= Day && o.CreatedAt < next)
            .Include(o => o.TableSession).ThenInclude(s => s.Table)
            .Include(o => o.Items).ThenInclude(i => i.MenuItem)
            .Include(o => o.Payment).ThenInclude(p => p!.Cashier)
            .Include(o => o.HandledBy)
            .Include(o => o.RejectReason)
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync();

        // Số liệu tổng của cả ngày, không phụ thuộc bộ lọc đang chọn
        TotalOrders = all.Count;
        CountByStatus = all.GroupBy(o => o.Status).ToDictionary(g => g.Key, g => g.Count());
        PaidAmount = all.Where(o => o.Status == OrderStatus.Paid).Sum(o => o.TotalAmount);

        IEnumerable<Models.Order> shown = all;
        if (Status is not null) shown = shown.Where(o => o.Status == Status);
        if (Q is not null)
            shown = shown.Where(o => o.Code.Contains(Q, StringComparison.OrdinalIgnoreCase)
                                     || o.TableSession.Table.Name.Contains(Q, StringComparison.OrdinalIgnoreCase));
        Orders = shown.ToList();
    }
}
