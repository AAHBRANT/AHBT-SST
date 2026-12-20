# Plano — Obra paralisada fora dos indicadores (2026-12-20)

Pedido do dono: ao marcar a obra como parada (ex.: recesso), o sistema para de contabilizar aqueles dias nas médias/indicadores ("não teve DDS, não teve isso..."). Precisa de HISTÓRICO de períodos: médias do mês descontam só os dias parados, mesmo após a retomada.

## Fatos do código
- `StatusObra` em `Domain/Enums/Enums.cs:39` (Planejada 1, EmAndamento 2, Paralisada 3, Concluida 4, Encerrada 5). JSON numérico.
- Status só muda via PUT `/api/obras/{id}` (`AtualizarObraCommand.cs:58`) e criação (`CriarObraCommand.cs:68`). Sync G-NESIS NÃO sobrescreve status manual.
- Brecha: Select de status em `TeamsApp/src/pages/ObrasPage.tsx:420-431`.
- Já existe `PausaEnvioObra` (`Domain/Entidades/Relatorios/RelatoriosAgendados.cs:131`) e helper `DestinatariosEnvio.ObrasPausadasAsync` (`Application/Relatorios/EnviosAutomaticos.cs:97-103`), usado por AvisoAssinaturaWhatsApp, EnviarAuditoriaAssinaturasCommand, AvisoDocumentosVencidos, PublicadorRelatorio.
- `AuditableEntity`: CreatedAtUtc/CreatedBy/UpdatedAtUtc/UpdatedBy/Ativo/RowVersion. Guardar também nome (`User.FindFirst("name")`, padrão `EnviosAgendadosController.cs:20`).
- RBAC: filtro global em `SstDbContext.cs:258-330` (padrão `ContatoObra` linha 296). Erros: InvalidOperationException→400, KeyNotFoundException→404, ValidationException→400, corpo `{ "erro": "..." }`.
- Novidade: usar versão `5.237.0` (5.236.0 já usada em outra branch). Não mexer em VERSAO_APP.

## (A) BACKEND

A1. Novo `Domain/Entidades/ParalisacaoObra.cs : AuditableEntity`: ObraId (Guid, SEM navegação), DataInicio (DateTime, data), DataRetornoPrevista (DateTime?, exclusivo), RetomarAutomaticamente (bool), DataRetorno (DateTime?, exclusivo; null=aberto), Motivo (MotivoParalisacaoObra), Observacao (string?, máx 500, obrigatória se Outro), StatusAnterior (StatusObra), RegistradaPorNome (string? 200), RetomadaPorNome (string? 200), RetomadaEmUtc (DateTime?), RetomadaAutomaticamente (bool).
Semântica: dia D parado se DataInicio <= D && (DataRetorno == null || D < DataRetorno).
Enum em Enums.cs: `MotivoParalisacaoObra { RecessoFeriasColetivas=1, ChuvaClima=2, EmbargoInterdicao=3, FaltaMaterial=4, DecisaoCliente=5, Outro=6 }`.

A2. Persistência: `Infrastructure/Persistencia/Configuracoes/ParalisacaoObraConfiguracao.cs` — tabela `ParalisacoesObra`, tamanhos, `HasOne<Obra>().WithMany().HasForeignKey(ObraId).OnDelete(Restrict)`, índice (ObraId, DataInicio), índice único filtrado ObraId com `[DataRetorno] IS NULL AND [Ativo] = 1`. DbSet em `IAppDbContext` e `SstDbContext`; filtro RBAC igual ContatoObra (sem navegar até Obra). Migration via EF CLI: `dotnet ef migrations add ParalisacoesObra -p src/AAHBRANT.SST.Infrastructure -s src/AAHBRANT.SST.Api`. Backfill no Up: obras Ativo=1 e Status=3 ganham período aberto (Motivo 6, StatusAnterior 2, RegistradaPorNome 'Sistema', observação "Criado automaticamente na atualização: a obra já estava paralisada. Confira a data de início.", DataInicio = CAST(COALESCE(UpdatedAtUtc, CreatedAtUtc) AS date)). Conferir colunas reais de AuditableEntity no INSERT.

A3. Serviço central `Application/Obras/Paralisacao/CalendarioObraAtiva.cs`:
- classe pura `PeriodosParalisacao`: Contem(dia), DiasParalisados(de, ateInclusivo), DiasAtivos(...), EmpurrarVencimento(desde, vencimento) (iterar até estabilizar).
- estáticos com IgnoreQueryFilters + Ativo: `ObrasParalisadasEmAsync(db, dia, ct)` → HashSet<Guid>; `PeriodosAsync(db, obraIds?, ct)` → Dictionary<Guid, PeriodosParalisacao>.
- interface `ICalendarioObraAtiva` (+ EstaParalisadaAsync) registrada em Application/DependencyInjection.cs.
- função pura `StatusEsperado(atual, abertaOuNull, hoje)`.

A4. MediatR em `Application/Obras/Paralisacao/`: ParalisacaoObraDto; ParalisarObraCommand (+validator: motivo válido, obs ≤500 e obrigatória em Outro, retornoPrevista > inicio, retomarAuto só com retornoPrevista, inicio entre hoje-90 e hoje+60 via FusoBrasilia.Hoje(); handler: obra via _db.Obras (RBAC, senão KeyNotFound), recusa Concluida/Encerrada, recusa período aberto existente, recusa sobreposição, StatusAnterior = atual se EmAndamento/Planejada senão EmAndamento, se inicio <= hoje → Status Paralisada, senão agendada); RetomarObraCommand (dataRetorno padrão hoje, ≤ hoje, ≥ inicio; == inicio → Ativo=false; volta StatusAnterior se ainda Paralisada); AtualizarParalisacaoObraCommand (correção + ressincroniza status); ExcluirParalisacaoObraCommand (soft delete + ressincroniza); ListarParalisacoesObraQuery (DataInicio desc); SincronizarParalisacoesObraCommand (Worker, idempotente: aplica agendadas e retomada automática com RetomadaPorNome "Retomada automática").

A5. Endpoints em `ObrasController.cs`:
| GET `/api/obras/{id}/paralisacoes` | organizacional:ver | 200 lista |
| POST `/api/obras/{id}/paralisacoes` | organizacional:editar | 201 dto |
| POST `/api/obras/{id}/paralisacoes/retomar` | organizacional:editar | 200 dto |
| PUT `/api/obras/{id}/paralisacoes/{paralisacaoId}` | organizacional:editar | 200 dto |
| DELETE `/api/obras/{id}/paralisacoes/{paralisacaoId}` | PoliticasAutorizacao.SomenteAdministrador | 204 |

A6. `AtualizarObraCommand`: pedir Paralisada quando não está → InvalidOperationException("Para paralisar a obra, use o botão Paralisar obra: ele registra o motivo e o período."); sair de Paralisada para EmAndamento/Planejada → "Para retomar, use o botão Retomar obra."; Paralisada→Concluida/Encerrada fecha o período aberto (DataRetorno = DataTerminoReal?.Date ?? hoje, nome "Obra concluída"). `CriarObraCommand` validator: Status != Paralisada ("Cadastre a obra e depois use Paralisar obra.").

A7. `ObraDto`: `ParalisacaoAtual` (ParalisacaoObraDto?, aberta: em curso ou agendada) e `PeriodosParalisacao` (List<PeriodoParalisacaoDto>{Inicio, Retorno}). Preencher em ListarObrasQuery e ObterObraPorIdQuery com uma consulta extra (sem Include).

A8. Consumidores:
1. `EnviosAutomaticos.ObrasPausadasAsync`: união com obras paralisadas hoje.
2. (opcional) `EnviosAgendados` ObraEnvioDto ganha `ObraParalisada`.
3. `AlertaEngineService`: parâmetro opcional `ICalendarioObraAtiva? calendario = null` (fallback); pular itens de obra paralisada hoje exceto módulo Acidente (não cria, não atualiza, não resolve). Conferir se cada provider preenche ObraId; se não, preencher com a obra do trabalhador quando viável.
4. `InspecaoPeriodicaAlertaProvider`: empurrar vencimento pelos dias parados; descrição "(prazo estendido pelos dias de paralisação)".
5. `PendenciasAutomaticasQueries.cs:63-83`: excluir obras paralisadas hoje.
6. DDS semanal: `DdsSemanalDiaDto` + `ObraParalisada` (bool) e `MotivoParalisacao` (string?) preenchidos em ObterDdsSemanalDetalheQuery quando não há registro no dia; `EncerrarDdsSemanalCommand` aceita registrados + dias paralisados sem registro >= 5; PDF (`ExportarDdsSemanalPdfQuery`) mostra "Obra paralisada — {motivo}". Não bloquear criar DDS/inspeção em obra parada.
7. Worker `RelatoriosAgendadosWorker.cs`: bloco try/catch com escopo chamando SincronizarParalisacoesObraCommand antes dos envios.

A9. Contrato JSON (camelCase, enums numéricos, datas de entrada "yyyy-MM-dd"):
```
ParalisacaoObraDto { id, obraId, dataInicio, dataRetornoPrevista|null, retomarAutomaticamente, dataRetorno|null, motivo:number, motivoDescricao, observacao|null, statusAnterior:number, situacao:'Agendada'|'EmCurso'|'Encerrada', diasParalisados:number, registradaPorNome|null, registradaEmUtc, retomadaPorNome|null, retomadaEmUtc|null, retomadaAutomaticamente }
motivoDescricao: "Recesso/férias coletivas","Chuva/clima","Embargo/interdição","Falta de material","Decisão do cliente","Outro"
PeriodoParalisacaoDto { inicio, retorno|null }
Obra: + paralisacaoAtual: ParalisacaoObraDto|null, periodosParalisacao: PeriodoParalisacaoDto[]
POST body: { motivo, dataInicio, dataRetornoPrevista?, retomarAutomaticamente, observacao? }
retomar body: { dataRetorno?, observacao? }
PUT body: { motivo, dataInicio, dataRetornoPrevista, retomarAutomaticamente, dataRetorno, observacao }
DDS semanal detalhe dias[]: + obraParalisada: boolean, motivoParalisacao: string|null
```

A10. NovidadesSeeder: versão "5.237.0", título "Obra paralisada fica fora dos indicadores", 20/12/2026; itens Novidade "Paralisar e retomar obra" e Melhoria "Indicadores sem falsa falta".

## (B) FRONTEND (`src/AAHBRANT.SST.TeamsApp/src`, `npx tsc -b`, `npm run lint`)
B1. `lib/paralisacaoObra.ts` (puro, só `import type`): obraParalisadaNoDia, obrasOperandoNoDia, diasParalisadosEntre, rotuloMotivoParalisacao, textoSeloParalisacao ("Obra paralisada desde 20/12 — Recesso/férias coletivas — retorno previsto 05/01" / "Paralisação agendada para 20/12 — ..."). Teste `tests-unit/paralisacaoObra.test.ts` (padrão regrasAlerta.test.ts).
B2. `lib/api.ts`: MotivoParalisacaoObra + labels, tipos do contrato, campos opcionais em Obra (`?? []`), métodos em api.obras: listarParalisacoes, paralisar, retomar, atualizarParalisacao, excluirParalisacao. Tipo do dia DDS semanal + campos.
B3. `components/obras/`: SeloObraParalisada (chip + variante banner com cor de marca via token), ParalisarObraDialog, RetomarObraDialog, HistoricoParalisacoesObra (editar; excluir só admin). Usar `@ui` existente.
B4. `ObrasPage.tsx`: legenda na coluna status, ações Paralisar/Retomar (permissão organizacional:editar na obra), banner no painel editar, Select sem opção Paralisada (desabilitado quando paralisada, só permitindo Concluída/Encerrada), seção Paralisações com histórico; criação sem Paralisada.
B5. `DashboardPage.tsx`: obrasOperando exclui paralisadas hoje; ddsHoje/KPI DDS usam obrasOperando + chip "N paralisada(s) — fora da contagem"; obra filtrada paralisada → valor '—' neutro; KPI Obras ativas chip paralisadas; tendência DDS exclui obras paralisadas no dia e remove dias sem nenhuma obra operando; ranking conformidade pula paralisadas (prop `paralisadas` no ConformidadePorObraCard); banner/legenda no topo.
B6. DDS semanal: DdsSemanalPage exclui paralisadas do aviso; DdsSemanalDetalhePage mostra chip "Obra paralisada" sem botões nos dias paralisados sem registro; podeEncerrar considera; texto do rodapé.
B7. Opcional: chip em EnviosAutomaticosTab.

## (C) Aceite
Recesso 20/12→05/01: obra aparece Paralisada com selo; DDS de hoje sem a obra; ranking/pop-up/envios/alertas sem ela (exceto acidente); semana pode encerrar; retomada automática em 05/01; histórico continua descontando; formulário não permite Paralisada direto; RBAC 404; backfill de já paralisadas.
Testes xUnit em `tests/AAHBRANT.SST.Application.Tests/Obras/` etc. (InMemory, FusoBrasilia.FixarRelogioUtc). `dotnet build SST-APP.sln`, `dotnet test`.

## (D) Riscos
Congelar alertas de obra parada (exceto Acidente) é decisão de produto — validar com Eng. de Segurança. DiasSemAcidente continua corrido. Backfill com data aproximada. Fuso Brasília. Sem push/deploy.
