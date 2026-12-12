using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using FitGym.Models;
using FitGym.Services;

namespace FitGym.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Receptionist,Member,Admin")]
    public class PaymentsController : ControllerBase
    {
        private readonly IPaymentService _paymentService;
        private readonly ISubscriptionService _subscriptionService;

        public PaymentsController(IPaymentService paymentService, ISubscriptionService subscriptionService)
        {
            _paymentService = paymentService;
            _subscriptionService = subscriptionService;
        }

        /// <summary>
        /// Record a successful payment and activate the linked subscription.
        /// POST: api/payments
        /// </summary>
        [HttpPost]
        public ActionResult<Payment> Record(PaymentRequest request)
        {
            // A member may pay only for their own subscription.
            if (User.IsInRole("Member"))
            {
                var claim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!int.TryParse(claim, out var callerId))
                {
                    return Unauthorized(new { error = "The token does not identify a member." });
                }

                var subscription = _subscriptionService.GetSubscription(request.SubscriptionId);
                if (subscription != null && subscription.MemberId != callerId)
                {
                    return Forbid();
                }
            }

            try
            {
                var payment = _paymentService.RecordPayment(request.SubscriptionId, request.Amount, request.Method);
                return CreatedAtAction(nameof(Record), payment);
            }
            catch (InvalidOperationException ex) when (ex.Message == "SUBSCRIPTION_NOT_FOUND")
            {
                return NotFound(new { error = "Subscription not found." });
            }
            catch (InvalidOperationException ex) when (ex.Message == "INVALID_AMOUNT")
            {
                return BadRequest(new { error = "The amount must be greater than zero." });
            }
        }
    }

    public class PaymentRequest
    {
        [Range(1, int.MaxValue, ErrorMessage = "SubscriptionId must be a positive id.")]
        public int SubscriptionId { get; set; }

        public decimal Amount { get; set; }

        [Required]
        [StringLength(30)]
        public string Method { get; set; } = string.Empty;
    }
}



