using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using FitGym.Models;
using FitGym.Services;

namespace FitGym.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class SubscriptionsController : ControllerBase
    {
        private readonly ISubscriptionService _subscriptionService;

        public SubscriptionsController(ISubscriptionService subscriptionService)
        {
            _subscriptionService = subscriptionService;
        }

        /// <summary>
        /// Create a new subscription for a member (payment handled separately).
        /// POST: api/subscriptions
        /// </summary>
        [HttpPost]
        [Authorize(Roles = "Member,Receptionist,Admin")]
        public ActionResult<Subscription> Create(CreateSubscriptionRequest request)
        {
            var memberId = request.MemberId;

            // A member subscribes only themselves; the id in the body is ignored in that case.
            if (User.IsInRole("Member"))
            {
                var claim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!int.TryParse(claim, out memberId))
                {
                    return Problem(detail: "The token does not identify a member.", statusCode: StatusCodes.Status401Unauthorized, title: "Unauthorized");
                }
            }

            try
            {
                var subscription = _subscriptionService.CreateSubscription(memberId, request.PlanId);
                return CreatedAtAction(nameof(GetActive), new { memberId }, subscription);
            }
            catch (InvalidOperationException ex) when (ex.Message == "MEMBER_NOT_FOUND")
            {
                return Problem(detail: "Member not found.", statusCode: StatusCodes.Status404NotFound, title: "Not found");
            }
            catch (InvalidOperationException ex) when (ex.Message == "PLAN_NOT_FOUND")
            {
                return Problem(detail: "Membership plan not found.", statusCode: StatusCodes.Status404NotFound, title: "Not found");
            }
        }

        /// <summary>
        /// Get one page of subscriptions, newest first.
        /// GET: api/subscriptions?memberId=1&amp;status=Active&amp;page=1&amp;pageSize=20
        /// </summary>
        /// <remarks>
        /// A member always sees their own subscriptions, whatever memberId they send;
        /// asking for somebody else's list is a 403. Without this the endpoint would
        /// hand out who bought which plan.
        /// </remarks>
        [HttpGet]
        [Authorize(Roles = "Member,Receptionist,Admin")]
        public ActionResult<PagedResult<Subscription>> GetAll(
            [FromQuery] int? memberId,
            [FromQuery] string? status,
            [FromQuery, Range(1, int.MaxValue)] int page = 1,
            [FromQuery, Range(1, 100)] int pageSize = 20)
        {
            if (User.IsInRole("Member"))
            {
                var claim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!int.TryParse(claim, out var selfId))
                {
                    return Problem(detail: "The token does not identify a member.", statusCode: StatusCodes.Status401Unauthorized, title: "Unauthorized");
                }
                if (memberId.HasValue && memberId.Value != selfId)
                {
                    return Forbid();
                }
                memberId = selfId;
            }

            return Ok(_subscriptionService.GetPage(memberId, status, page, pageSize));
        }

        /// <summary>
        /// Get the active subscription for a member.
        /// GET: api/subscriptions/active/{memberId}
        /// </summary>
        [HttpGet("active/{memberId}")]
        public ActionResult<Subscription> GetActive(int memberId)
        {
            // Same rule as the list above: a member may read only their own subscription.
            if (User.IsInRole("Member"))
            {
                var claim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!int.TryParse(claim, out var selfId))
                {
                    return Problem(detail: "The token does not identify a member.", statusCode: StatusCodes.Status401Unauthorized, title: "Unauthorized");
                }
                if (memberId != selfId)
                {
                    return Forbid();
                }
            }

            var subscription = _subscriptionService.GetActiveSubscription(memberId);
            if (subscription == null)
            {
                return NotFound();
            }
            return Ok(subscription);
        }
    }

    public class CreateSubscriptionRequest
    {
        [Range(1, int.MaxValue, ErrorMessage = "MemberId must be a positive id.")]
        public int MemberId { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "PlanId must be a positive id.")]
        public int PlanId { get; set; }
    }
}



