using LibraryManagement.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace LibraryManagement.Data;

// Store route metadata only. Never write posted form fields or credentials to the log.
public class DeskAuditFilter(AuthenticationDbContext auth, ILogger<DeskAuditFilter> log) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var result = await next();
        var route = context.RouteData.Values;
        var controller = route["controller"]?.ToString();
        var http = context.HttpContext;
        if (!HttpMethods.IsPost(http.Request.Method) || !http.User.AtDesk() ||
            controller is not ("Books" or "Categories" or "Members" or "Loans" or "Reservations") ||
            result.Result is not RedirectToActionResult redirect || result.Exception != null) return;
        var id = route["id"] ?? redirect.RouteValues?["id"];
        var action = $"{controller}/{route["action"]} {id}".TrimEnd();
        var actor = http.User.Identity!.Name!;
        try
        {
            auth.Audit.Add(new() { Actor = actor, Action = action });
            await auth.SaveChangesAsync();
        }
        catch (Exception error)
        {
            // The catalogue transaction is already committed. Do not invite a duplicate submission.
            log.LogError(error, "Could not record desk request {Action} by {Actor}", action, actor);
        }
    }
}
