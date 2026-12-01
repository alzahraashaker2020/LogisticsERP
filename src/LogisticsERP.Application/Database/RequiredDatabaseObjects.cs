using LogisticsERP.Domain;
namespace LogisticsERP.Application.Database;
public static class RequiredDatabaseObjects
{
    public static IReadOnlyList<DatabaseObject> All { get; } =
    [
        new("ops", "Shipment", "U"),
        new("ops", "CollectionTransaction", "U"),
        new("ops", "CashHandover", "U"),
        new("fin", "Settlement", "U"),
        new("fin", "Payment", "U"),
        new("fin", "LedgerEntry", "U"),
        new("audit", "FinancialChangeLog", "U"),
        new("fin", "usp_Phase4_ConfirmPayment", "P"),
        new("fin", "usp_Phase4_ReversePayment", "P"),
        new("fin", "usp_Phase3_ApproveCODSettlement", "P")
    ];
}

