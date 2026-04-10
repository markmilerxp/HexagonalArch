using Application.DTOs;
using Application.Mappers;
using Domain.Entities;
using Domain.Ports;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[Route("api/[controller]")]
[ApiController]
public class PropostasController(IPropostaService propostaService, IMessageService messageService, ILogger<PropostasController> logger) : ControllerBase
{

    /// <summary>
    /// Listar todas as propostas
    /// </summary>
    /// <returns>Lista de todas as propostas cadastradas no sistema</returns>
    /// <remarks>
    /// Retorna um array com todas as propostas existentes, incluindo informações como ID, nome do cliente, valor da cobertura e status atual.
    /// </remarks>
    [HttpGet]
    public async Task<IActionResult> GetAllPropostas()
    {
        try
        {
            var propostas = await propostaService.GetAllPropostasAsync();
            var propostasDto = propostas.Select(p => p.ToDto());
            return Ok(propostasDto);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Erro ao obter propostas");
            return StatusCode(500, "Erro interno do servidor");
        }
    }

    /// <summary>
    /// Criar uma nova proposta de seguro
    /// </summary>
    /// <param name="dto">Dados para criação da proposta (nome do cliente e valor da cobertura)</param>
    /// <returns>A proposta criada com ID gerado automaticamente</returns>
    /// <remarks>
    /// Cria uma nova proposta com status inicial "EmAnalise". O ID da proposta é gerado automaticamente pelo sistema.
    /// </remarks>
    [HttpPost]
    public async Task<IActionResult> CriarProposta([FromBody] CriarPropostaDto dto)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var proposta = await propostaService.CriarPropostaAsync(
                dto.ClienteNome,
                dto.ValorCobertura
            );

            return CreatedAtAction(nameof(GetPropostaById), new { id = proposta.PropostaId }, proposta.ToDto());
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Erro ao criar proposta");
            return StatusCode(500, "Erro interno do servidor");
        }
    }

    /// <summary>
    /// Obter proposta por ID
    /// </summary>
    /// <param name="id">ID único da proposta a ser consultada</param>
    /// <returns>Os dados completos da proposta solicitada</returns>
    /// <remarks>
    /// Busca uma proposta específica pelo seu ID. Retorna erro 404 se a proposta não for encontrada.
    /// </remarks>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetPropostaById(Guid id)
    {
        try
        {
            var proposta = await propostaService.GetPropostaByIdAsync(id);
            if (proposta == null)
            {
                return NotFound($"Proposta com ID {id} não encontrada");
            }

            return Ok(proposta.ToDto());
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Erro ao obter proposta {PropostaId}", id);
            return StatusCode(500, "Erro interno do servidor");
        }
    }

    /// <summary>
    /// Atualizar proposta (nome, valor, status). A data de atualização é definida automaticamente no servidor.
    /// </summary>
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> AtualizarProposta(Guid id, [FromBody] AtualizarPropostaDto dto)
    {
        try
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);
            var novoStatus = dto.Status.ToStatusProposta();
            var proposta = await propostaService.AtualizarPropostaAsync(id, dto.ClienteNome, dto.ValorCobertura, novoStatus);
            return Ok(proposta.ToDto());
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Erro ao atualizar proposta {PropostaId}: {Message}", id, ex.Message);
            return BadRequest(ex.Message);
        }
    }

    /// <summary>
    /// 🔄 Alterar status da proposta
    /// </summary>
    /// <remarks>
    /// ## Status Disponíveis:
    /// 
    /// | Status | Valor | Descrição |
    /// |--------|-------|-----------|
    /// | **EmAnalise** | 1 | Proposta em análise (status inicial) |
    /// | **Aprovada** | 2 | Proposta aprovada para contratação |
    /// | **Rejeitada** | 3 | Proposta rejeitada |
    /// | **Contratada** | 4 | Proposta contratada (status final) |
    /// 
    /// ## Regras de Transição:
    /// - ✅ **EmAnalise** → **Aprovada** ou **Rejeitada**
    /// - ✅ **Aprovada** → **Contratada** (apenas via contratação)
    /// - ❌ **Contratada** → Nenhum outro status (status final)
    /// - ❌ **Rejeitada** → Nenhum outro status
    /// 
    /// ## Retorno:
    ///   "status": "Aprovada"
    /// </remarks>
    [HttpPut("{id:guid}/status")]
    public async Task<IActionResult> AtualizarStatusProposta(Guid id, [FromBody] AtualizarStatusPropostaDto dto)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }            
            
            // Obter proposta atual para comparar status
            var propostaAtual = await propostaService.GetPropostaByIdAsync(id);
            if (propostaAtual == null)
            {
                return NotFound($"Proposta com ID {id} não encontrada");
            }

            //hexagonal é melhor desacoplamento entre persistência e contrato da API,
            //mesmo com um pouco mais de mapeamento na controller/ aplicação.
            var statusAnterior = propostaAtual.Status;
            var novoStatus = dto.Status.ToStatusProposta();

            // Atualizar status da proposta (já publica evento automaticamente)
            var proposta = await propostaService.AtualizarStatusPropostaAsync(id, novoStatus);

            return Ok(proposta.ToDto());
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Erro interno ao atualizar status da proposta {PropostaId}: {Message}", id, ex.Message);
            return BadRequest(ex.Message);
        }
    }

    /// <summary>
    /// Excluir proposta (somente se não estiver contratada)
    /// </summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> ExcluirProposta(Guid id)
    {
        try
        {
            var excluida = await propostaService.ExcluirPropostaAsync(id);
            if (!excluida)
                return NotFound($"Proposta com ID {id} não encontrada");
            return NoContent();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Erro ao excluir proposta {PropostaId}: {Message}", id, ex.Message);
            return BadRequest(ex.Message);
        }
    }
}