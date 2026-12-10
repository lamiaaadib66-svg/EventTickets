using EventTickets.Core.Services;
using EventTickets.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace EventTickets.Web.Controllers;

public class EventsController(TicketingService ticketing) : Controller
{
    private const int PageSize = 6;

    public async Task<IActionResult> Index(EventSearchVm vm)
    {
        vm.Result = await ticketing.SearchEventsAsync(vm.Q, vm.Type, vm.From, vm.To, vm.MaxPrice, vm.Sort, vm.Page, PageSize);
        vm.Types = await ticketing.GetEventTypesAsync();
        return View(vm);
    }

    public async Task<IActionResult> Details(int id)
    {
        var e = await ticketing.GetEventAsync(id);
        return e == null ? NotFound() : View(e);
    }

    public IActionResult Error() => View();
}
