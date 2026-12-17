using EodbFactory.Domain;
using Microsoft.EntityFrameworkCore;

namespace EodbFactory.Infrastructure;

public sealed class DomainDiscoveryStore : IDomainDiscoveryStore
{
    private readonly FactoryDbContext _database;

    public DomainDiscoveryStore(FactoryDbContext database) => _database = database;

    public async Task<IReadOnlyList<DomainDiscoveryRecord>> ListAsync(Guid projectId, CancellationToken cancellationToken) =>
        await _database.DomainDiscoveries.Where(record => record.ProjectId == projectId).OrderBy(record => record.Sequence).ToListAsync(cancellationToken);

    public async Task AddAsync(DomainDiscoveryRecord record, CancellationToken cancellationToken)
    {
        _database.DomainDiscoveries.Add(record);
        await _database.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(DomainDiscoveryRecord record, CancellationToken cancellationToken)
    {
        _database.DomainDiscoveries.Update(record);
        await _database.SaveChangesAsync(cancellationToken);
    }
}
