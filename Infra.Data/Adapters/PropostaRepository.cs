using Domain.Entities;
using Domain.Ports;
using Infra.Data.Context;
using Microsoft.EntityFrameworkCore;

namespace Infra.Data.Adapters;

public class PropostaRepository(SqlServerContext context) : IPropostaRepository
{
    private readonly SqlServerContext _context = context;

    public async Task<IEnumerable<Proposta>> GetAllAsync()
    {
        return await _context.Propostas.AsNoTracking().ToListAsync();
    }

    public async Task<Proposta?> GetByIdAsync(Guid id)
    {
        return await _context.Propostas.FirstOrDefaultAsync(p => p.PropostaId == id);
    }

    public async Task<Proposta> InsertAsync(Proposta proposta)
    {
        ArgumentNullException.ThrowIfNull(proposta);

        _context.Propostas.Add(proposta);
        await _context.SaveChangesAsync();
        return proposta;
    }

    public async Task<Proposta> UpdateAsync(Proposta proposta)
    {

        //TODO --- SaveChanges ficar no service/unit-of-work (um único ponto), pois nao tem consistencia ao 
        //         tentar gravar duas propostas ao mesmo tempo

        //---------------------------------------
        // TODO - ou usar outbox gravar em banco registro na tabela OutboxMessages (payload do evento de status)
        //        e um worker para ler essa tabela e publicar o evento de status atualizado (ex: PropostaAprovadaEvent)

        //------------------------------------------------------------------

        //   ou usar begintransaction ou
        //   rowversioning (otimistic concurrency) para garantir que a proposta não seja atualizada por outro processo ao mesmo tempo
        
        //-----------------------------------------------------------------


        //await using var tx = await _context.Database.BeginTransactionAsync();
        //try
        //{
        //    await _propostaRepository.UpdateAsync(proposta);      
        //    await _contratacaoRepository.InsertAsync(contratacao); 

        //    await _context.SaveChangesAsync(); // commit lógico único
        //    await tx.CommitAsync();
        //}
        //catch
        //{
        //    await tx.RollbackAsync();
        //    throw;
        //}

        if (proposta is null)
        {
            throw new ArgumentNullException(nameof(proposta));
        }

        _context.Propostas.Update(proposta);
        await _context.SaveChangesAsync();
        return proposta;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var proposta = await _context.Propostas.FirstOrDefaultAsync(p => p.PropostaId == id);
        if (proposta is null)
        {
            return false;
        }

        _context.Propostas.Remove(proposta);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<IEnumerable<Proposta>> GetByStatusAsync(StatusProposta status)
    {
        return await _context.Propostas
            .AsNoTracking()
            .Where(p => p.Status == status)
            .ToListAsync();
    }

}
