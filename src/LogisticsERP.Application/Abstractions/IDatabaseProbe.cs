using LogisticsERP.Domain;
namespace LogisticsERP.Application.Abstractions;
public interface IDatabaseProbe
{
    Task<bool> CanConnectAsync(CancellationToken cancellationToken);
    Task<DatabaseReadiness> CheckReadinessAsync(CancellationToken cancellationToken);
}
public sealed record DatabaseReadiness(bool Connected, string Database, IReadOnlyList<string> MissingObjects)
{
    public bool Ready => Connected && MissingObjects.Count == 0;
}

