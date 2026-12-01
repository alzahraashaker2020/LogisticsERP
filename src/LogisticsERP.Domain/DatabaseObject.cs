namespace LogisticsERP.Domain;
public sealed record DatabaseObject(string Schema, string Name, string Type)
{
    public string QualifiedName => $"{Schema}.{Name}";
}

