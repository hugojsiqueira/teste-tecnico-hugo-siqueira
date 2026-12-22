# Test Drive — Sistema de agendamento

Aplicação web para consulta de veículos disponíveis e agendamento de test drives por concessionária. Evolução do CRUD de veículos para o fluxo de reserva com React, ASP.NET Core 10 e Oracle.

## Pré-requisitos

- [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0)
- Docker com Docker Compose
- Node.js 22.12+ (ou compatível)
- Python 3 (opcional, para executar o teste de integração)

## Executar a aplicação

### 1. Banco Oracle

Na raiz do repositório, inicie o Oracle Free 23, aguarde o healthcheck e execute o script de criação do schema **uma única vez** em um banco vazio:

```bash
docker compose up -d --wait --wait-timeout 300
docker compose exec -T oracle sqlplus -s "testdrive/TestdriveLocal123@//localhost:1521/FREEPDB1" "@/schema.sql"
```

O script [Data/schema.sql](Data/schema.sql) é o schema inicial versionado; cria tabelas, chaves, índices, constraints e duas concessionárias com veículos de exemplo. Não há dependência de PostgreSQL. Após o primeiro uso, os dados ficam no volume do Oracle; não execute novamente o script em um banco já inicializado. Para um Oracle existente, execute o mesmo script via SQL*Plus no schema da aplicação, com permissão de criação de tabelas.

As credenciais acima são exclusivamente para desenvolvimento local. O Compose publica a porta somente no localhost. Substitua as senhas por variáveis de ambiente `ORACLE_ADMIN_PASSWORD` e `ORACLE_APP_PASSWORD` antes da primeira inicialização, se desejar.

### 2. Backend

Abra `VehicleApi.csproj` no Rider ou execute, na raiz:

```bash
dotnet restore VehicleApi.csproj
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "User Id=testdrive;Password=TestdriveLocal123;Data Source=localhost:1521/FREEPDB1"
dotnet watch --project VehicleApi.csproj run
```

Em outro ambiente, configure a variável `ConnectionStrings__DefaultConnection` com as credenciais do seu schema Oracle. Não versione senhas reais. A API usa a porta **5080** no perfil Development. Swagger: http://localhost:5080/swagger.

### 3. Frontend

Em outro terminal:

```bash
cd frontend
npm install
npm run dev
```

Acesse http://localhost:5173. Vite usa proxy de `/api` para `http://localhost:5080`. Escolha a unidade, selecione um veículo disponível, informe cliente, data, hora e duração; a mesma tela permite consultar, filtrar e cancelar reservas. Os erros de negócio da API aparecem no frontend.

## Regras de negócio e configuração

As políticas são persistidas em `Dealerships`, são lidas na confirmação da reserva e podem ser alteradas no banco (uma interface administrativa não é requisito). Todas as datas de reserva são interpretadas no fuso IANA da unidade; a API recebe o horário local sem offset em `startLocal`, persiste timestamps UTC e retorna timestamps com offset UTC.

| Política | Belém Centro | Belém Norte |
|---|---|---|
| Funcionamento | Seg–Sáb, 09h–18h | Seg–Sex, 08h–17h |
| Fuso | America/Belem | America/Belem |
| Antecedência mínima | 60 min | 120 min |
| Limite de agendamento | 30 dias | 21 dias |
| Preparação entre test drives | 15 min | 20 min |
| Prazo de cancelamento direto | 120 min | 180 min |
| Duração mínima/máxima | 30–90 min | 30–60 min |

- O test drive inteiro deve caber no expediente. O intervalo de preparação bloqueia o veículo depois do término, porém pode terminar após o expediente.
- Antecedência e limite máximo são medidos em relação ao relógio UTC do servidor; os limites são inclusivos.
- Cliente exige nome e pelo menos um meio de contato válido. Telefones são normalizados removendo caracteres de formatação; e-mail é aparado e convertido para minúsculas. Se ambos forem informados, ambos devem ser válidos.
- Uma reserva só pode usar um veículo disponível da unidade escolhida. A chave estrangeira composta `(VehicleId, DealershipId)` também impede inconsistências de unidade no banco.
- O fluxo de status é **Scheduled → Cancelled**. Cancelar uma reserva já cancelada ou após o prazo retorna 409; não existe bypass administrativo nesta versão. Motivo e data de cancelamento são preservados e o registro deixa de bloquear a agenda.
- A API permite atualizar dados e disponibilidade do veículo, mas não permite transferi-lo de unidade nem excluir seu histórico. Tornar indisponível impede novas reservas, preservando as existentes.
- Os dados dos clientes são cadastrados por reserva; unificação de clientes e tratamento de duplicidades são melhorias futuras.

## Prevenção de reservas concorrentes

Uma checagem de disponibilidade apenas no frontend ou um `AnyAsync` isolado não impediria duas requisições de lerem a agenda vazia simultaneamente.

A aplicação abre uma transação Oracle e executa `SELECT ... FOR UPDATE` na linha do veículo antes de verificar disponibilidade e conflitos. As operações de reserva, cancelamento e atualização de disponibilidade usam o mesmo bloqueio. Em READ COMMITTED, a segunda requisição espera o término da primeira e consulta o estado confirmado. Assim, um conflito retorna 409, sem criar registros parciais.

Para intervalo solicitado [início, fim), há conflito se `inícioExistente < fim + preparo` e `fimExistente > início - preparo`. Igualdade exata no limite não conflita. Reservas canceladas são desconsideradas. A inserção do cliente e do agendamento ocorre na mesma transação. O bloqueio é por veículo e compartilhado pelo banco, não pela memória da API.

## Endpoints

| Método | Rota | Sucesso |
|---|---|---|
| GET | /api/health | 200 |
| GET | /api/dealerships | 200 |
| GET | /api/vehicles?dealershipId=&available=true | 200 |
| GET | /api/vehicles/{id} | 200 |
| POST | /api/vehicles | 201 |
| PUT | /api/vehicles/{id} | 200 |
| GET | /api/appointments?dealershipId=&from=&to=&vehicleId=&status= | 200 |
| GET | /api/appointments/{id} | 200 |
| POST | /api/appointments | 201 |
| POST | /api/appointments/{id}/cancel | 200 |

Os filtros de período são datas locais inclusivas (`YYYY-MM-DD`); `dealershipId` é obrigatório ao listar agendamentos, permitindo consultas por unidade. Status aceitos: `Scheduled`, `Cancelled`. A Swagger UI e o arquivo [VehicleApi.http](VehicleApi.http) contêm exemplos.

Exemplo de agendamento (ajuste o horário para um dia válido futuro):

```json
{
  "dealershipId": "11111111-1111-4111-8111-111111111111",
  "vehicleId": "33333333-3333-4333-8333-333333333333",
  "customerName": "Cliente de teste",
  "phone": "(91) 99999-9999",
  "startLocal": "2026-12-23T10:00:00",
  "durationMinutes": 30
}
```

Erros utilizam ProblemDetails (application/problem+json), com `status`, `title`, `detail` e `code` nos erros de negócio. Validação de DTOs retorna 400 com `errors`; recursos inexistentes, 404; conflito de agenda, prazo e disponibilidade, 409. A API não expõe exceções Oracle ao cliente.

## Organização técnica

```text
React / HTTP → Controllers → Services / BookingRules → EF Core → Oracle
                                 ↓
                         VehicleLock (transação)
```

- Controllers tratam HTTP, Services executam casos de uso, DTOs definem o contrato e Entities modelam dados.
- `BookingRules` concentra regras testáveis sem banco; `TimeProvider` é injetado para controlar o relógio.
- O DbContext scoped gerencia unidade de trabalho e rastreamento do EF Core. SQL parametrizado é usado somente para o lock Oracle.
- IDs são GUIDs textuais em VARCHAR2(36), facilitando inspeção e binding consistente no comando de lock.
- O schema SQL é o contrato de persistência inicial, sem geração automática de DDL ao iniciar a API.

## Testes

Regras puras, sem iniciar o banco:

```bash
dotnet run --project tests/RuleTests/RuleTests.csproj
```

Integração, com Oracle e API de desenvolvimento rodando:

```bash
python3 tests/smoke_test.py
```

O smoke test cria registros descartáveis de teste (use um schema de desenvolvimento), verifica as validações, normalização, filtros, código duplicado, preparação nos limites, cancelamento, reabertura da agenda e duas solicitações simultâneas ao mesmo veículo. O GitHub Actions restaura, compila, inicializa Oracle Free com o script SQL, executa os testes e compila o React.

## Decisões técnicas

- Separação de responsabilidades entre Controllers, Services, Interfaces,
  DTOs e Entities, facilitando a manutenção e a realização de testes.
- Utilização do Entity Framework Core para persistência e comunicação
  com o banco de dados Oracle.
- Centralização das regras de negócio na camada de serviços, garantindo
  que as validações não dependam do frontend.
- Controle de concorrência por meio de transações e bloqueios no banco
  de dados (SELECT FOR UPDATE), evitando agendamentos simultâneos
  conflitantes para o mesmo veículo.
- Persistência de datas em UTC, considerando o fuso horário de cada
  concessionária durante as validações de agendamento.
- Padronização das respostas de erro utilizando ProblemDetails e
  códigos de status HTTP apropriados.
- Utilização do React com Vite para construção de uma interface simples
  e integrada à API.
- Utilização do Docker Compose para facilitar a configuração
  do ambiente de banco de dados.
- Configuração do GitHub Actions para compilação e execução
  automatizada dos testes.

## Limitações conhecidas

- A aplicação não possui autenticação e autorização de usuários,
  conforme o escopo definido.
- As configurações das concessionárias são realizadas diretamente
  no banco de dados, sem uma interface administrativa.
- Não há suporte a feriados ou horários especiais de funcionamento.
- O fluxo de agendamentos contempla apenas os estados Scheduled
  e Cancelled.
- A listagem de registros não possui paginação.
- Não há um mecanismo de consolidação de clientes duplicados.
- Não foram implementadas notificações por e-mail ou SMS.
- O frontend não possui testes automatizados de ponta a ponta.
- A criação do schema é realizada por meio de um script SQL
  versionado, sem migrations automatizadas.

## Próximas etapas

Em uma próxima etapa de desenvolvimento, seriam priorizadas:

1. Implementação de autenticação e autorização por perfil de usuário
   e concessionária.
2. Criação de uma interface administrativa para gerenciamento
   das regras de agendamento.
3. Ampliação da cobertura de testes, incluindo testes de ponta
   a ponta e cenários de alta concorrência.
4. Implementação de paginação e otimização das consultas.
5. Adequação ao tratamento e à proteção de dados pessoais,
   considerando os requisitos da LGPD.
6. Implementação de migrations para evolução do banco de dados.
7. Configuração de observabilidade, logs estruturados,
   métricas e monitoramento.
8. Preparação da aplicação para implantação em produção.
