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
        /// Get one page of payments, newest first.
        /// GET: api/payments?subscriptionId=100&amp;memberId=1&amp;page=1&amp;pageSize=20
        /// </summary>
        /// <remarks>
        /// A member always sees their own payments, whatever memberId they send; asking
        /// for somebody else's is a 403. The reception desk sees every payment, which is
        /// what it needs to reconcile the till at the end of the day.
        /// </remarks>
        [HttpGet]
        [Authorize(Roles = "Receptionist,Member,Admin")]
        public ActionResult<PagedResult<Payment>> GetAll(
            [FromQuery] int? subscriptionId,
            [FromQuery] int? memberId,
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

            return Ok(_paymentService.GetPage(subscriptionId, memberId, page, pageSize));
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
                    return Problem(detail: "The token does not identify a member.", statusCode: StatusCodes.Status401Unauthorized, title: "Unauthorized");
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
                return Problem(detail: "Subscription not found.", statusCode: StatusCodes.Status404NotFound, title: "Not found");
            }
            catch (InvalidOperationException ex) when (ex.Message == "INVALID_AMOUNT")
            {
                return Problem(detail: "The amount must be greater than zero.", statusCode: StatusCodes.Status400BadRequest, title: "Invalid payment amount");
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




