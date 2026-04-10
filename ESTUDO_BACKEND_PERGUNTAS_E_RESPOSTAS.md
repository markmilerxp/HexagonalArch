# Estudo Backend - Perguntas e Respostas

## 1) A contratação é idempotente?
**Resposta:**  
Parcialmente sim: se já existir contratação para `PropostaId`, o serviço retorna a contratação existente com `jaExistia = true`, em vez de criar duplicado.

## 2) O que garante que não existam duas contratações para a mesma proposta?
**Resposta:**  
`Contratacao` usa `PropostaId` como chave primária na tabela (`HasKey(e => e.PropostaId)`), então o modelo já representa 1:1 por proposta.

## 3) O backend aplica validação por DataAnnotations no DTO?
**Resposta:**  
Os controllers checam `ModelState.IsValid`, mas a validação de regra principal está no domínio/serviço. Se não houver DataAnnotations nos DTOs, `ModelState` tende a passar e as regras são barradas mais abaixo.

## 4) Como os erros são retornados pela API?
**Resposta:**  
Depende do endpoint:  
- Em vários pontos de negócio, o controller retorna `BadRequest(ex.Message)`.  
- Erros inesperados podem retornar `StatusCode(500, "Erro interno do servidor")`.  
- Busca por ID inexistente retorna `404`.

## 5) O endpoint `GET /api/contratacoes/propostas` faz join no banco?
**Resposta:**  
Ele busca listas separadas (`propostas` e `contratacoes`) e combina em memória via dicionário por `PropostaId`.

## 6) Existe transação explícita no fluxo de contratação (mudar status + inserir contratação)?
**Resposta:**  
Não há transação explícita no serviço. O fluxo faz:  
1) marca proposta como contratada,  
2) insere contratação.  
Em caso de falha entre essas etapas, pode existir necessidade de estratégia de compensação/transação.

## 7) O que acontece ao excluir proposta inexistente?
**Resposta:**  
`DeleteAsync` retorna `false`; o controller devolve `404 NotFound`.

## 8) A exclusão de proposta contratada é bloqueada em qual camada?
**Resposta:**  
Na camada de aplicação (`PropostaServiceManager`), antes de chamar `DeleteAsync`, verificando existência em `Contratacoes`.

## 9) Existe regra de integridade no relacionamento Contratacao -> Proposta?
**Resposta:**  
Sim. FK de `Contratacao.PropostaId` para `Proposta.PropostaId` com `DeleteBehavior.Restrict`.

## 10) Como evitam inconsistência sem transação explícita no contratar?
**Resposta:**  
Hoje não existe garantia total de consistência nessa etapa. O fluxo atual pode atualizar a proposta para `Contratada` e depois inserir a contratação em chamadas separadas; se houver falha entre elas, pode ocorrer estado parcial. A mitigação atual é parcial (idempotência e constraint no banco). Para resolver de forma robusta: transação única (update + insert) e, se houver mensageria, considerar Outbox.

## 11) Como rastreiam auditoria de mudança de status?
**Resposta:**  
Hoje, principalmente via **logs** (`ILogger`) e via publicação de evento com `StatusEventService`. Isso ajuda rastreamento operacional, mas auditoria “forte” (consultável e persistida) normalmente exige uma tabela de histórico (ex.: `PropostaStatusHistorico`) com `PropostaId`, status anterior/novo, timestamp e usuário/correlationId.

## 12) Há lock/controle de concorrência para duas contratações simultâneas da mesma proposta?
**Resposta:**  
Não há lock explícito de aplicação. A proteção principal é no banco: `Contratacao` tem chave única por `PropostaId` (PK), então não permite duplicidade. Ainda assim, pode haver corrida e uma requisição falhar. Para robustez: transação + isolamento adequado e/ou controle otimista (rowversion).

## 13) Qual política para padronizar erros (400/404/500) e payload de erro?
**Resposta:**  
Hoje não há um padrão único formal: alguns endpoints retornam `BadRequest(ex.Message)`, outros `StatusCode(500, "...")`, e validações usam `ModelState`. A recomendação é padronizar com `ProblemDetails` (RFC 7807) e mapear consistentemente 400/404/409/422/500 com payload estável (`title`, `status`, `detail`, `traceId`, `errors`).

## 14) Há publicação de evento quando muda status?
**Resposta:**  
Sim, o serviço usa `StatusEventService` em fluxos de aprovação/contratação para publicar mudança de status.

## 15) Por que usamos `ControllerBase` do .NET em vez de uma base própria?
**Resposta:**  
Porque `ControllerBase` já é a base padrão para APIs no ASP.NET Core e entrega recursos essenciais sem precisar reinventar:
- Helpers HTTP (`Ok`, `BadRequest`, `NotFound`, `CreatedAtAction`, `StatusCode`)
- `ModelState`, `HttpContext`, `Request`, `User`
- Integração nativa com `[ApiController]` e pipeline do framework.

## 16) Poderíamos ter uma base de controller mais resumida no projeto?
**Resposta:**  
Sim. Podemos criar uma classe como `ApiBaseController : ControllerBase` para padronizar resposta e erro da aplicação (ex.: envelope de retorno, mapeamento de exceções, helpers comuns).  
Mesmo assim, ela normalmente **herda de `ControllerBase`**; não substitui a base do framework.

## 17) Quando vale criar uma base própria de controller?
**Resposta:**  
Quando houver repetição frequente entre controllers, por exemplo:
- Mesmo formato de resposta em todos endpoints
- Tratamento de exceções de domínio repetido
- Regras comuns de logging/correlação
- Convenções de erro e payload padronizado

Se não há essa repetição forte, usar diretamente `ControllerBase` mantém o código mais simples.

---

# Infraestrutura - Perguntas e Respostas (foco cliente)

## 18) Por que usamos RabbitMQ (mensageria) em vez de só chamadas síncronas HTTP?
**Resposta:**  
Para desacoplar processos, reduzir acoplamento temporal (não “travar” a requisição esperando tudo), permitir processamento assíncrono e suportar evolução (novos consumidores) sem mudar o produtor. No nosso caso, eventos de **mudança de status** podem ser consumidos por outras partes sem impactar a API.

## 19) Como garantimos entrega e como lidamos com mensagens duplicadas?
**Resposta:**  
Do jeito que está, a publicação usa mensagem **persistente** (`props.Persistent = true`) e fila **durable**. Em mensageria, normalmente se assume **at-least-once** (pode duplicar), então o consumidor deve ser **idempotente**. Hoje o projeto tem idempotência explícita no fluxo de contratação via banco (PK por `PropostaId`), mas para consumo de eventos ainda não existe uma política completa de idempotência/deduplicação.

## 20) O que acontece se o RabbitMQ estiver fora do ar?
**Resposta:**  
Depende da configuração `RabbitMQ:Enabled`.  
- Se `true`: o `RabbitMQService` tenta conectar na inicialização; se falhar, tende a falhar a inicialização.  
- Se `false`: usa `NoOpMessageService` e a API sobe sem publicar eventos (degradação funcional).

## 21) Por que usamos uma fila única (`status.queue`) em vez de filas por evento?
**Resposta:**  
Simplicidade. Uma fila única reduz configuração inicial e facilita começar. A troca por filas/roteamento por evento (ex.: `proposta.aprovada`, `proposta.contratada`) faz sentido quando há múltiplos tipos de eventos/consumidores e necessidade de governança (DLQ, prioridade, escalabilidade por tipo).

## 22) Como tratamos retry e DLQ quando o consumer falha?
**Resposta:**  
Hoje não há DLQ/retry explícito no código do consumer e o consumo está com `autoAck: true`, ou seja, o broker considera a mensagem “processada” assim que entrega. Para robustez real, o usual é `autoAck: false`, confirmar (`ack`) só após sucesso, e configurar DLQ + retry/backoff.

## 23) Por que escolhemos SQL Server + EF Core?
**Resposta:**  
Por ser stack comum no ecossistema .NET, ter boa integração com EF Core, suportar transações, constraints, e atender bem o modelo relacional (Proposta/Contratação) com integridade referencial e consultas simples.

## 24) Como lidamos com concorrência em atualizações críticas (ex.: duas contratações simultâneas)?
**Resposta:**  
Hoje não há lock explícito. A proteção forte é o banco: `Contratacao` usa `PropostaId` como PK (impede duplicidade). Ainda assim pode haver “race condition” e uma das requisições pode falhar. Para robustez: transação + isolamento adequado e/ou controle otimista (rowversion).

## 25) Por que o fluxo de contratação não usa transação explícita (update proposta + insert contratação)?
**Resposta:**  
Hoje o desenho prioriza simplicidade, mas cria risco de estado parcial se falhar entre etapas. A melhoria típica é mover `SaveChanges` para o nível do caso de uso e envolver as duas operações em uma transação única.

## 26) Se adotarmos Outbox, por que é melhor do que publicar direto no Rabbit no mesmo método?
**Resposta:**  
Porque garante consistência entre banco e mensageria: o evento é gravado na tabela Outbox **no mesmo commit** das mudanças do domínio. A publicação no Rabbit passa a ser assíncrona/reprocessável por worker, evitando “salvei no banco mas não publiquei” (ou o inverso).

## 27) Como a configuração controla ambientes (dev/homolog/prod)?
**Resposta:**  
Via `appsettings.json`, `appsettings.Development.json` e variáveis de ambiente. Ex.: `RabbitMQ:Enabled`, host/porta/usuário/senha/vhost/fila e connection string do SQL Server mudam por ambiente sem alterar código.

## 28) Qual padrão de observabilidade usamos para rastrear uma requisição ponta a ponta?
**Resposta:**  
Hoje existe logging via `ILogger`, mas não há padrão explícito de **correlationId**/tracing distribuído no código. Uma evolução comum é padronizar `traceId`/correlation header, logs estruturados e (se necessário) OpenTelemetry.

## 29) Onde aplicamos timeout/retry/circuit breaker para dependências (Rabbit/banco)?
**Resposta:**  
No código atual não há política central (ex.: Polly). O esperado em produção é aplicar resiliência em pontos de integração (mensageria, HTTP externo) com timeouts e retries controlados.

## 30) Por que usar Docker Compose e como garantimos ordem/saúde dos serviços?
**Resposta:**  
Compose simplifica subir API + SQL Server + RabbitMQ localmente. A ordem correta costuma ser garantida por **healthchecks** e retries no cliente; o projeto já tem exemplo de healthcheck no `docker-compose.yml` para Rabbit.

## 31) Como protegemos RabbitMQ e SQL Server em produção (segredos e acesso)?
**Resposta:**  
Usando secrets/variáveis de ambiente (não versionar senha), usuários/vhosts dedicados no Rabbit (evitar `guest/guest`), TLS quando aplicável, e políticas de rede (firewall/VNet/SG) para limitar acesso.

## 32) Como gerenciamos schema do banco e rollback (migrations)?
**Resposta:**  
O projeto usa EF Core, então o caminho natural é migrations (`dotnet ef migrations add` / `dotnet ef database update`). Em produção, o ideal é ter pipeline controlado (migração versionada) e estratégia de rollback (geralmente via migração reversa ou deploy anterior + script).

## 33) Por que criamos dois tipos de interface: uma para Repository e outra para Service?
**Resposta:**  
Porque elas têm **responsabilidades diferentes** e isso mantém a arquitetura mais limpa.

- **Interfaces de Repository** (`IPropostaRepository`, `IContratacaoRepository`)
  - representam a **porta de persistência**
  - focam em operações de dados (buscar, inserir, atualizar, deletar)
  - escondem o detalhe do EF Core/SQL

- **Interfaces de Service** (`IPropostaService`, `IContratacaoService`, `IMessageService`)
  - representam a **porta de caso de uso/negócio** (ou integração)
  - coordenam regras e múltiplas operações (ex.: contratar = validar status + atualizar proposta + criar contratação + publicar evento)
  - não devem “vazar” detalhes de banco

Separar as duas evita que:
- controller fale direto com repositório (acopla API ↔ dados)
- regra de negócio fique espalhada em queries
- a persistência vire “o centro” do sistema
