using Dawab.Application.DTOs.Investments;
using Dawab.Application.DTOs.Users;

namespace Dawab.Web.ViewModels;

public class AdminInvestorDetailsViewModel
{
    public AdminUserReviewDto Investor { get; set; } = null!;
    public List<InvestmentDto> Investments { get; set; } = new();
    public decimal ApprovedInvestmentTotal => Investments
        .Where(investment => investment.Status == Dawab.Domain.Enums.InvestmentStatus.Approved)
        .Sum(investment => investment.Amount);
    public int PendingInvestmentsCount => Investments
        .Count(investment => investment.Status == Dawab.Domain.Enums.InvestmentStatus.PendingApproval);
    public decimal TotalPayout => Investments.Sum(investment => investment.TotalPayout ?? 0m);
}
