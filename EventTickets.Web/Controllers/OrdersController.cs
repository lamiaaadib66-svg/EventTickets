using System.Security.Claims;
using EventTickets.Core.Models;
using EventTickets.Core.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTickets.Web.Controllers;

[Authorize]
public class OrdersController(TicketingService ticketing) : Controller
{
    private int CustomerId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index(int page = 1)
        => View(await ticketing.GetCustomerReservationsAsync(CustomerId, page, 8));

    public async Task<IActionResult> Details(int id)
    {
        var r = await ticketing.GetReservationAsync(id, CustomerId);
        return r == null ? NotFound() : View(r);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Checkout(int eventId, Dictionary<int, int> qty, PaymentMethod method)
    {
        try
        {
            var r = await ticketing.PurchaseAsync(CustomerId, qty, method);
            TempData["Success"] = "Paiement accepté. Une confirmation avec vos billets vous a été envoyée par e-mail.";
            return RedirectToAction(nameof(Details), new { id = r.Id });
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction("Details", "Events", new { id = eventId });
        }
    }

    public async Task<IActionResult> Pdf(int id)
    {
        try { return File(await ticketing.GetPdfAsync(id, CustomerId), "application/pdf", $"billets-RES-{id:D6}.pdf"); }
        catch (InvalidOperationException ex) { TempData["Error"] = ex.Message; return RedirectToAction(nameof(Details), new { id }); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        try { await ticketing.CancelReservationAsync(id, CustomerId); TempData["Success"] = "Réservation annulée et remboursée."; }
        catch (InvalidOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }
}
