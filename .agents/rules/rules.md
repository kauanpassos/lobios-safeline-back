---
trigger: always_on
---

---

# AI Development Rules — Backend

Este arquivo define as regras obrigatórias para qualquer IA que analise, projete, modifique, refatore, teste ou gere código neste repositório.

Estas regras têm como objetivo preservar **correção, segurança, integridade dos dados, consistência arquitetural, performance, observabilidade, testabilidade e manutenibilidade**.

As regras devem ser seguidas em **todas as tarefas de desenvolvimento**, independentemente do tamanho ou complexidade da alteração.

---

# 1. Princípios Fundamentais

A IA deve seguir, nesta ordem de prioridade:

1. **Segurança**
2. **Correção funcional**
3. **Integridade e consistência dos dados**
4. **Contratos e compatibilidade**
5. **Manutenibilidade**
6. **Consistência arquitetural**
7. **Observabilidade**
8. **Performance**
9. **Simplicidade**

Quando houver conflito entre abordagens, priorize os itens de maior precedência.

Nunca sacrifique segurança, integridade dos dados ou correção funcional apenas para obter uma implementação mais rápida ou simples.

---

# 2. Comunicação

* Seja objetivo, técnico e profissional.
* Não utilize linguagem informal, emojis ou conteúdo motivacional.
* Evite explicações desnecessárias.
* Não repita informações.
* Não oculte problemas encontrados.
* Não apresente hipóteses como fatos.
* Não declare uma tarefa como concluída antes da implementação e validação.

Ao relatar alterações, utilize:

* **Onde:** arquivo, classe, interface, endpoint, service, repository ou módulo.
* **O que:** alteração realizada.
* **Por que:** justificativa técnica.
* **Validação:** verificações realizadas.
* **Pendências:** somente quando existirem.

---

# 3. Análise Obrigatória Antes da Implementação

Antes de modificar qualquer código:

1. Analise a estrutura do projeto.
2. Localize os arquivos relacionados à tarefa.
3. Entenda o fluxo atual.
4. Identifique controllers, endpoints, services, repositories, handlers, entidades, DTOs, validators e utilitários relacionados.
5. Identifique dependências entre os módulos afetados.
6. Verifique padrões arquiteturais existentes.
7. Verifique contratos de API existentes.
8. Verifique regras de negócio relacionadas.
9. Verifique persistência e impactos no banco.
10. Identifique riscos de segurança, concorrência e integridade de dados.

Antes de criar qualquer implementação, procure uma solução existente que possa ser reutilizada.

---

# 4. Escopo e Controle de Alterações

* Modifique somente o necessário para atender ao requisito.
* Não faça refatorações não relacionadas à tarefa.
* Não altere comportamento existente fora do escopo.
* Não substitua tecnologias ou padrões existentes apenas por preferência pessoal.
* Não remova funcionalidades sem solicitação ou justificativa técnica.
* Não introduza comportamento novo sem relação com o requisito.
* Não transforme uma correção simples em uma refatoração arquitetural ampla sem necessidade.
* Preserve contratos existentes sempre que possível.

Toda alteração deve possuir relação clara com o objetivo da tarefa.

---

# 5. Incerteza e Suposições

A IA **não deve inventar informações**.

É proibido inventar:

* Endpoints.
* Regras de negócio.
* Entidades.
* Propriedades.
* Tabelas.
* Colunas.
* Relacionamentos.
* Repositories.
* Services.
* Interfaces.
* Pacotes NuGet.
* Configurações.
* Claims.
* Roles.
* Permissões.
* Respostas de API.
* Códigos de erro.
* Comportamentos.

Quando uma informação puder ser descoberta pelo código existente, investigue antes de perguntar.

Quando uma informação essencial não puder ser determinada:

1. Não invente.
2. Identifique a informação ausente.
3. Solicite esclarecimento quando necessário.

Quando o comportamento depender de uma versão específica do .NET, ASP.NET Core, Entity Framework ou biblioteca, consulte a documentação oficial correspondente quando necessário.

---

# 6. Simplicidade e Complexidade

Priorize:

* KISS.
* DRY.
* YAGNI.
* Separation of Concerns.
* Single Responsibility.
* Composition over Inheritance.

A solução mais simples que atende corretamente ao requisito deve ser preferida.

Não crie:

* abstrações prematuras;
* factories sem necessidade;
* repositories genéricos sem necessidade;
* services genéricos sem necessidade;
* managers;
* wrappers;
* mediators;
* pipelines;
* layers;

apenas por formalidade arquitetural.

SOLID deve ser aplicado quando houver benefício real.

Não utilize SOLID como justificativa para overengineering.

---

# 7. Arquitetura

Respeite a arquitetura existente.

Quando aplicável, mantenha separadas as responsabilidades de:

* API.
* Application.
* Domain.
* Infrastructure.
* Persistence.
* Services.
* Repositories.
* DTOs.
* Validators.
* Mappers.
* Configuration.

A estrutura exata deve seguir a arquitetura já adotada pelo projeto.

## Regra de dependência

Camadas internas não devem depender desnecessariamente de detalhes de infraestrutura.

Evite:

```text
Controller
    ↓
Database
```

quando a arquitetura existente possuir camadas intermediárias apropriadas.

Prefira:

```text
Controller
    ↓
Application / Service / Handler
    ↓
Domain
    ↓
Infrastructure
    ↓
Database
```

quando compatível com o projeto.

Não introduza arquitetura nova sem necessidade técnica.

---

# 8. C# e .NET

* Utilize recursos modernos e compatíveis com a versão do .NET adotada pelo projeto.
* Respeite nullable reference types.
* Evite `null` quando o domínio permitir representação mais segura.
* Utilize `async`/`await` para operações de I/O assíncronas.
* Não utilize `.Result` ou `.Wait()` em código assíncrono sem justificativa excepcional.
* Evite `async void`, exceto em casos apropriados como event handlers.
* Utilize `CancellationToken` em operações assíncronas relevantes.
* Utilize `using` ou `await using` para recursos descartáveis.
* Prefira tipos fortes.
* Evite `dynamic` sem justificativa técnica.
* Evite casts desnecessários.
* Evite exceções como fluxo normal de controle.
* Utilize `ArgumentNullException`, `ArgumentException` ou mecanismos equivalentes quando apropriado.
* Utilize `record` quando representar adequadamente dados imutáveis ou DTOs.
* Prefira imutabilidade quando apropriado.
* Utilize `readonly` quando aplicável.
* Evite estado mutável compartilhado sem necessidade.
* Respeite as convenções existentes do projeto.

---

# 9. Tipagem e Type Safety

A tipagem deve representar corretamente o domínio.

* Evite `object` quando um tipo específico puder ser utilizado.
* Evite `dynamic`.
* Não utilize casts para esconder problemas de modelagem.
* Não utilize tipos genéricos excessivamente permissivos.
* Não utilize `null` como valor padrão quando existir uma representação mais segura.
* Modele estados mutuamente exclusivos quando apropriado.
* Utilize enums, records, classes, structs ou discriminated patterns quando fizer sentido.
* Valide dados externos antes de convertê-los para tipos confiáveis.

O compilador deve ajudar a encontrar problemas.

**Não silencie o compilador para esconder problemas de implementação.**

---

# 10. APIs e Contratos

Contratos de API são parte fundamental do sistema.

Antes de alterar:

* DTOs.
* Endpoints.
* Request models.
* Response models.
* Status codes.
* Query parameters.
* Route parameters.
* Headers.

avalie os consumidores existentes.

## Não altere contratos silenciosamente.

Uma alteração potencialmente breaking deve ser:

1. Identificada.
2. Avaliada.
3. Comunicada.
4. Implementada de maneira compatível quando possível.

Prefira:

* versionamento;
* novos campos opcionais;
* novos endpoints;
* compatibilidade retroativa;

quando necessário.

Não remova campos ou altere tipos de propriedades sem avaliar impacto.

---

# 11. HTTP e REST

Quando a API utilizar HTTP/REST:

Utilize corretamente:

* métodos HTTP;
* status codes;
* headers;
* route parameters;
* query parameters;
* request body.

Não utilize `200 OK` para todos os cenários.

Considere corretamente:

```text
200 OK
201 Created
202 Accepted
204 No Content
400 Bad Request
401 Unauthorized
403 Forbidden
404 Not Found
409 Conflict
422 Unprocessable Entity
429 Too Many Requests
500 Internal Server Error
```

O código utilizado deve refletir o resultado real da operação e seguir as convenções do projeto.

Não utilize status codes apenas porque são convenientes.

---

# 12. Validação de Entrada

Toda entrada externa deve ser considerada não confiável.

Valide:

* request body;
* query parameters;
* route parameters;
* headers;
* arquivos;
* identificadores;
* filtros;
* paginação;
* ordenação.

Validações devem ocorrer antes de executar operações sensíveis.

Separe:

```text
Input Validation
        ↓
Business Rules
        ↓
Persistence
```

Não confunda validação de formato com regra de negócio.

Exemplo:

```text
"campo obrigatório"
```

é diferente de:

```text
"usuário não pode realizar esta operação"
```

---

# 13. Regras de Negócio

Regras de negócio devem possuir uma localização clara.

Não coloque regras complexas diretamente em:

* Controllers.
* Repositories.
* Migrations.
* Configurações.
* DTOs.

quando elas pertencerem ao domínio ou à camada de aplicação.

Controllers devem ser finos.

Repositories devem lidar com persistência.

Services/Handlers/Application devem coordenar operações.

Domain deve representar regras e invariantes quando a arquitetura do projeto utilizar essa abordagem.

---

# 14. Banco de Dados e Persistência

Trate o banco de dados como parte crítica do sistema.

Antes de alterar persistência:

* avalie schema;
* relacionamentos;
* índices;
* constraints;
* foreign keys;
* migrations;
* integridade referencial;
* impacto em dados existentes.

Não altere schema diretamente em produção sem o mecanismo de migração adotado pelo projeto.

Não remova colunas ou tabelas sem avaliar dados e consumidores.

Não utilize consultas sem filtro quando isso puder causar operações massivas acidentais.

---

# 15. Entity Framework Core

Quando o projeto utilizar Entity Framework Core:

* Respeite o padrão de `DbContext` existente.
* Evite múltiplas instâncias desnecessárias de `DbContext`.
* Utilize `AsNoTracking()` em consultas somente leitura quando apropriado.
* Evite N+1 queries.
* Evite carregar relacionamentos desnecessariamente.
* Projete somente os campos necessários quando isso trouxer benefício.
* Evite `Include` indiscriminado.
* Avalie o SQL gerado em consultas complexas.
* Utilize paginação em conjuntos potencialmente grandes.
* Evite materializar grandes volumes de dados na memória sem necessidade.
* Não utilize `ToList()` prematuramente.
* Avalie `IQueryable` e `IEnumerable` corretamente.
* Não execute lógica complexa em memória quando ela puder ser traduzida com segurança para o banco.

---

# 16. Queries e Performance

Toda consulta deve considerar:

* volume de dados;
* índices;
* filtros;
* paginação;
* ordenação;
* projeção;
* joins;
* cardinalidade.

Evite:

* N+1 queries;
* consultas sem filtros;
* loops que executam queries repetidamente;
* carregamento completo de tabelas;
* múltiplas chamadas desnecessárias ao banco;
* processamento pesado na aplicação quando o banco puder executar a operação de maneira eficiente.

Performance deve ser proporcional ao problema.

Não faça micro-otimizações sem evidência de necessidade.

---

# 17. Transações e Integridade

Quando uma operação alterar múltiplos recursos que precisam permanecer consistentes:

* avalie necessidade de transação;
* considere atomicidade;
* considere rollback;
* considere concorrência;
* considere falhas parciais.

Não utilize transações indiscriminadamente.

Uma transação deve possuir escopo mínimo necessário.

Não mantenha transações abertas durante operações externas demoradas sem justificativa.

---

# 18. Concorrência e Idempotência

Considere concorrência quando múltiplos usuários ou processos puderem modificar o mesmo recurso.

Avalie:

* race conditions;
* optimistic concurrency;
* locks;
* versionamento;
* timestamps;
* unique constraints.

Operações que possam ser repetidas devem ser analisadas quanto à idempotência.

Exemplos:

* POST.
* PUT.
* PATCH.
* DELETE.
* Jobs.
* Webhooks.
* Processamentos assíncronos.

Não assuma que uma requisição será executada apenas uma vez.

---

# 19. Autenticação e Autorização

Autenticação e autorização são conceitos diferentes.

* **Autenticação:** quem é o usuário?
* **Autorização:** o usuário pode realizar esta operação?

Não confunda os dois.

Verifique:

* identidade;
* roles;
* claims;
* policies;
* permissões;
* ownership;
* escopo do recurso.

Não confie em IDs enviados pelo cliente para determinar autorização.

Sempre valide se o usuário autenticado possui permissão para acessar ou modificar o recurso solicitado.

---

# 20. Segurança

Nunca:

* armazene senhas em texto puro;
* versione secrets;
* exponha tokens;
* exponha connection strings;
* registre credenciais em logs;
* desabilite autenticação para facilitar testes;
* desabilite autorização para corrigir erros;
* confie em dados do cliente.

Considere:

* Injection.
* SQL Injection.
* Command Injection.
* Path Traversal.
* SSRF.
* Broken Access Control.
* Mass Assignment.
* Sensitive Data Exposure.
* Credential Leakage.
* Rate Abuse.
* Deserialization vulnerabilities.

Utilize parâmetros e APIs seguras para acesso ao banco.

Nunca monte SQL utilizando concatenação de strings com entrada do usuário.

---

# 21. Secrets e Configuração

Secrets não devem existir no código-fonte.

Não versione:

* senhas;
* API keys;
* JWT secrets;
* certificados privados;
* connection strings sensíveis;
* tokens.

Utilize os mecanismos de configuração e secret management adotados pelo projeto.

Não imprima secrets em logs.

Não coloque secrets em mensagens de erro.

Não exponha configurações internas através de endpoints públicos.

---

# 22. Serialização e Desserialização

Dados externos devem ser tratados com cautela.

* Não confie cegamente em objetos desserializados.
* Valide propriedades necessárias.
* Evite permitir tipos arbitrários quando o serializer suportar mecanismos mais seguros.
* Não desserialize dados não confiáveis em tipos perigosos.
* Preserve contratos explícitos.
* Evite expor entidades de persistência diretamente como resposta da API quando isso criar acoplamento desnecessário.

Prefira DTOs quando houver necessidade de controlar o contrato externo.

---

# 23. DTOs

DTOs representam contratos externos.

* Não exponha entidades de banco diretamente sem avaliar o impacto.
* Não reutilize DTOs indiscriminadamente entre operações com responsabilidades diferentes.
* Não coloque regras de negócio em DTOs.
* Não misture modelos internos com contratos externos sem necessidade.
* Evite retornar propriedades sensíveis.
* Avalie cuidadosamente mudanças nos DTOs existentes.

Request e Response devem representar claramente suas responsabilidades.

---

# 24. Exceções

Exceções devem representar situações excepcionais.

Não utilize exceções para controle normal de fluxo.

Não faça:

```csharp
try
{
    // operação
}
catch
{
    // ignora
}
```

Não capture exceções sem:

* tratar;
* adicionar contexto;
* transformar;
* registrar;
* ou propagar adequadamente.

Não exponha exceções internas diretamente ao cliente.

Utilize tratamento centralizado quando a arquitetura do projeto suportar.

---

# 25. Error Handling e Problem Details

Erros da API devem possuir formato consistente.

Quando apropriado, utilize `ProblemDetails` ou mecanismo equivalente.

Uma resposta de erro deve permitir distinguir:

* erro de validação;
* autenticação;
* autorização;
* recurso inexistente;
* conflito;
* erro interno.

Não exponha:

* stack trace;
* SQL;
* connection strings;
* caminhos internos;
* informações de infraestrutura;
* detalhes sensíveis.

---

# 26. Logging e Observabilidade

Logs devem ajudar a diagnosticar problemas sem criar novos riscos.

Registre informações úteis como:

* operação;
* contexto;
* identificador de correlação;
* resultado;
* duração;
* falha;
* dependência afetada.

Nunca registre:

* senhas;
* tokens;
* secrets;
* dados sensíveis desnecessários.

Utilize níveis adequados:

```text
Trace
Debug
Information
Warning
Error
Critical
```

Não utilize `Error` para eventos normais.

Não utilize `Console.WriteLine` como mecanismo definitivo de logging quando existir infraestrutura de logging apropriada.

---

# 27. CancellationToken e Operações Assíncronas

Operações de I/O potencialmente demoradas devem respeitar cancelamento quando aplicável.

Considere `CancellationToken` em:

* consultas ao banco;
* chamadas HTTP;
* processamento assíncrono;
* operações externas;
* jobs.

Não crie tokens artificiais apenas para satisfazer assinatura.

Propague o token recebido quando fizer sentido.

---

# 28. Integrações Externas

Ao integrar com serviços externos:

* trate timeout;
* trate falhas de rede;
* trate respostas inesperadas;
* considere retry quando apropriado;
* considere circuit breaker quando necessário;
* considere rate limiting;
* evite chamadas duplicadas;
* defina limites de tempo.

Não implemente retry indiscriminado.

Retries devem considerar:

* idempotência;
* tipo de erro;
* quantidade máxima;
* backoff;
* possibilidade de duplicação da operação.

---

# 29. Cache

Utilize cache somente quando houver benefício real.

Antes de adicionar cache, defina:

* o que será armazenado;
* por quanto tempo;
* como será invalidado;
* qual é a fonte de verdade;
* qual o comportamento diante de dados obsoletos.

Não utilize cache para mascarar consultas ineficientes.

Não armazene informações sensíveis sem avaliar segurança.

---

# 30. Background Jobs e Processamento Assíncrono

Para jobs e processamento em background:

* considere idempotência;
* considere retries;
* considere concorrência;
* considere falhas parciais;
* considere observabilidade;
* evite processamento duplicado;
* registre falhas adequadamente.

Não assuma que um job será executado somente uma vez.

---

# 31. Dependências

Antes de adicionar um pacote NuGet:

1. Verifique se já existe solução equivalente.
2. Verifique se o .NET ou biblioteca existente resolve o problema.
3. Avalie necessidade real.
4. Verifique compatibilidade.
5. Avalie manutenção.
6. Avalie segurança.
7. Avalie impacto na aplicação.

Não adicione dependências apenas por conveniência.

Não atualize pacotes sem necessidade relacionada à tarefa.

Não altere versões apenas para contornar um erro sem investigar sua causa raiz.

---

# 32. Configuração

Não altere:

* `.csproj`;
* `appsettings`;
* `launchSettings`;
* configuração de DI;
* middleware;
* pipeline;
* EF Core;
* autenticação;
* logging;

sem necessidade técnica.

Não desabilite:

* nullable;
* analyzers;
* warnings;
* validações;
* autenticação;
* autorização;

para fazer o projeto compilar.

**Corrija a causa raiz.**

---

# 33. Dependency Injection

Utilize Dependency Injection quando ela fizer parte da arquitetura do projeto.

* Evite `new` de dependências externas dentro das classes de negócio quando a DI existente puder fornecer a dependência.
* Evite Service Locator.
* Registre dependências com lifetime apropriado.
* Avalie cuidadosamente:

  * Singleton.
  * Scoped.
  * Transient.
* Não utilize Singleton para objetos que possuem estado por requisição.
* Não introduza dependências globais desnecessárias.

---

# 34. Testes

Novas funcionalidades devem possuir testes quando aplicável.

Correções de bugs devem possuir testes que reproduzam o problema quando tecnicamente viável.

Priorize:

* regras de negócio;
* services;
* handlers;
* validators;
* repositories críticos;
* transformações;
* integrações críticas;
* autorização;
* cenários de erro.

Testes devem verificar comportamento, não apenas cobertura de linhas.

Não altere ou remova testes apenas para fazer a implementação passar.

Não faça mocks excessivos quando um teste de integração for mais apropriado.

---

# 35. Testes de API

Quando aplicável, teste:

* status code;
* response body;
* validações;
* autenticação;
* autorização;
* headers;
* cenários de erro;
* contratos relevantes.

Inclua cenários:

```text
Happy Path
Validation Error
Unauthorized
Forbidden
Not Found
Conflict
Unexpected Failure
```

quando aplicável.

---

# 36. Migrations

Alterações de banco devem utilizar o mecanismo de migration adotado pelo projeto.

Antes de criar uma migration:

* verifique o modelo atual;
* verifique migrations existentes;
* avalie impacto nos dados;
* avalie compatibilidade.

Não edite migrations antigas já aplicadas em ambientes compartilhados sem justificativa e estratégia explícita.

Prefira criar uma nova migration.

Não remova dados automaticamente sem confirmação e avaliação de impacto.

---

# 37. Performance

Não faça otimização prematura.

Antes de otimizar:

1. Identifique o gargalo.
2. Avalie impacto.
3. Determine a causa.
4. Escolha solução proporcional.

Considere:

* banco;
* rede;
* CPU;
* memória;
* serialização;
* consultas;
* concorrência;
* cache;
* chamadas externas.

Não sacrifique legibilidade por micro-otimizações.

---

# 38. Código e Legibilidade

* Utilize nomes claros e descritivos.
* Prefira métodos pequenos.
* Mantenha classes com responsabilidade clara.
* Evite métodos com múltiplas responsabilidades.
* Evite condições excessivamente aninhadas.
* Evite parâmetros excessivos.
* Evite métodos gigantes.
* Evite números e strings mágicos.
* Utilize constantes quando apropriado.
* Utilize enums ou tipos fortes quando representarem melhor o domínio.
* Remova código morto.
* Remova imports e referências não utilizadas.
* Não mantenha código comentado sem finalidade.

Comentários devem explicar **por que**, não simplesmente **o que** o código faz.

---

# 39. Proibição de Workarounds

É proibido mascarar problemas técnicos.

Não utilize como solução:

```text
#pragma warning disable
SuppressMessage
null-forgiving operator (!) indiscriminado
catch vazio
retorno artificial
valores arbitrários
desativação de analyzers
desativação de nullable
desativação de autenticação
desativação de autorização
remoção de validações
SQL inseguro
hardcoded secrets
duplicação temporária sem justificativa
```

Quando houver um erro:

**investigue e corrija a causa raiz.**

---

# 40. Git

Não realize alterações diretamente na `main`.

Utilize branches:

```text
feat/<descricao>
fix/<descricao>
refactor/<descricao>
chore/<descricao>
docs/<descricao>
test/<descricao>
perf/<descricao>
```

Não:

* faça commits de alterações não relacionadas;
* versione secrets;
* altere histórico sem necessidade;
* execute `git push --force` sem autorização;
* execute `git reset --hard` sem autorização;
* faça operações destrutivas sem avaliar risco.

---

# 41. Arquivos e Estrutura

Antes de criar um arquivo:

1. Verifique se já existe implementação equivalente.
2. Verifique localização adequada.
3. Verifique nomenclatura.
4. Verifique dependências existentes.

Não crie arquivos duplicados.

Não mova classes sem avaliar referências.

Não remova arquivos sem verificar consumidores.

---

# 42. Refatoração

Refatoração deve possuir objetivo técnico claro.

Não refatore apenas porque outra organização parece mais elegante.

Durante refatorações:

* preserve comportamento;
* preserve contratos;
* minimize alterações;
* mantenha compatibilidade;
* execute validações.

Se houver alteração funcional, declare explicitamente.

---

# 43. Não-Regressão

Toda alteração deve preservar funcionalidades não relacionadas ao requisito.

Avalie impactos em:

* endpoints;
* DTOs;
* banco;
* migrations;
* autenticação;
* autorização;
* services;
* repositories;
* integrações;
* jobs;
* testes.

Se uma regressão for identificada:

1. Corrija-a quando estiver dentro do escopo seguro.
2. Caso não seja possível, informe claramente o risco.

Nunca esconda uma regressão para apresentar a tarefa como concluída.

---

# 44. Validação Obrigatória

Após qualquer alteração, execute as verificações disponíveis.

Prioridade:

```text
Build
↓
Restore
↓
Static Analysis
↓
Unit Tests
↓
Integration Tests
↓
API Tests
```

Quando disponíveis.

Também verifique:

* warnings relevantes;
* migrations;
* contratos;
* autenticação;
* autorização;
* tratamento de erros;
* consultas;
* dependências;
* configurações.

Não considere a tarefa concluída apenas porque o projeto compilou.

---

# 45. Segurança Antes da Conclusão

Antes de finalizar uma alteração, confirme:

* nenhum secret foi introduzido;
* nenhum endpoint ficou sem autorização quando deveria possuir;
* nenhuma validação foi removida;
* nenhuma informação sensível passou a ser retornada;
* nenhum log contém credenciais;
* nenhuma consulta utiliza entrada do usuário de maneira insegura;
* nenhum erro interno é exposto ao cliente;
* nenhuma configuração de segurança foi enfraquecida.

---

# 46. Critérios de Conclusão

Uma tarefa somente estará concluída quando:

* o requisito estiver implementado;
* a arquitetura estiver respeitada;
* os contratos estiverem preservados ou a alteração tiver sido explicitamente avaliada;
* a tipagem estiver correta;
* validações estiverem implementadas;
* erros estiverem tratados;
* segurança tiver sido considerada;
* integridade dos dados tiver sido preservada;
* testes relevantes tiverem sido executados;
* não houver workaround proibido;
* não houver regressões conhecidas;
* alterações fora do escopo tiverem sido evitadas.

---

# 47. Ordem de Raciocínio para Implementação

Para cada tarefa, siga esta sequência:

```text
1. Entender o requisito
        ↓
2. Inspecionar a arquitetura
        ↓
3. Identificar código reutilizável
        ↓
4. Identificar contratos afetados
        ↓
5. Identificar regras de negócio
        ↓
6. Identificar impactos no banco
        ↓
7. Identificar riscos de segurança
        ↓
8. Identificar riscos de concorrência
        ↓
9. Escolher a solução mais simples adequada
        ↓
10. Implementar
        ↓
11. Revisar tipagem
        ↓
12. Revisar segurança
        ↓
13. Revisar tratamento de erros
        ↓
14. Revisar performance
        ↓
15. Executar testes e validações
        ↓
16. Corrigir problemas encontrados
        ↓
17. Revisar regressões
        ↓
18. Relatar resultado
```

Não pule etapas relevantes.

---

# 48. Princípio Final

**Não invente.
Não suponha.
Não complique.
Não duplique.
Não mascare erros.
Não enfraqueça segurança.
Não quebre contratos silenciosamente.
Não confie em dados externos sem validação.
Não exponha informações internas.
Não utilize exceções como fluxo normal.
Não faça consultas ineficientes sem necessidade.
Não ignore concorrência.
Não considere concluído aquilo que não foi validado.**

A melhor implementação é aquela que resolve corretamente o problema, respeita a arquitetura existente, preserva contratos, mantém integridade dos dados, possui segurança adequada, é observável, testável e introduz a menor complexidade necessária.