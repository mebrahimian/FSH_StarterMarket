using System;
using System.Collections.Generic;
using System.Text;

namespace FSH.Modules.MarketIntelligence.Domain.Enums;

public enum PortfolioOwnershipMovementType
{
    Unchanged = 0,
    InitialBalance = 1,
    NewEntry = 2,
    ReEntry = 3,
    Increase = 4,
    Decrease = 5,
    FullExit = 6,
    UnconfirmedEntry = 7,
    UnconfirmedChange = 8
}

public enum PortfolioOwnershipReportContinuity
{
    Unknown = 0,
    FirstReport = 1,
    Consecutive = 2,
    ReportGap = 3
}
public enum PortfolioOwnershipCapitalAdjustmentStatus
{
    Unknown = 0,
    NoChange = 1,
    ShareRatioOnly = 2,
    CapitalTermsVerified = 3
}
