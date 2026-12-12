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
            try
            {
                var subscription = _subscriptionService.CreateSubscription(request.MemberId, request.PlanId);
                return CreatedAtAction(nameof(GetActive), new { memberId = request.MemberId }, subscription);
            }
            catch (InvalidOperationException ex) when (ex.Message == "MEMBER_NOT_FOUND")
            {
                return NotFound(new { error = "Member not found." });
            }
            catch (InvalidOperationException ex) when (ex.Message == "PLAN_NOT_FOUND")
            {
                return NotFound(new { error = "Membership plan not found." });
            }
        }

        /// <summary>
        /// Get the active subscription for a member.
        /// GET: api/subscriptions/active/{memberId}
        /// </summary>
        [HttpGet("active/{memberId}")]
        public ActionResult<Subscription> GetActive(int memberId)
        {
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


