# Tests d'Intégration Kafka - Ecom2Micro

## 📋 Vue d'ensemble

Ce projet contient les tests d'intégration pour l'infrastructure Kafka avec **Testcontainers**, permettant de tester Producer et Consumer dans un environnement Kafka réel et isolé.

## 🛠️ Technologies

- **xUnit** : Framework de tests
- **Testcontainers** : Containers Docker éphémères pour tests
- **FluentAssertions** : Assertions fluides
- **Confluent.Kafka** : Client Kafka
- **Kafka Image** : confluentinc/cp-kafka:7.5.0

## 🏗️ Structure

```
Integration.Tests/
├── Fixtures/
│   └── KafkaTestFixture.cs          # Fixture Kafka réutilisable
├── Kafka/
│   ├── KafkaProducerTests.cs        # Tests Producer
│   └── KafkaConsumerTests.cs        # Tests Consumer
└── Integration.Tests.csproj
```

## 📦 Installation

```bash
cd backend/tests/Integration.Tests
dotnet restore
```

## ▶️ Exécution des tests

### Tous les tests

```bash
dotnet test
```

### Tests spécifiques

```bash
# Tests Producer uniquement
dotnet test --filter "FullyQualifiedName~KafkaProducerTests"

# Tests Consumer uniquement
dotnet test --filter "FullyQualifiedName~KafkaConsumerTests"

# Test spécifique
dotnet test --filter "FullyQualifiedName~KafkaProducer_Publish_Success"
```

### Avec détails

```bash
dotnet test --logger "console;verbosity=detailed"
```

## 🧪 Tests Disponibles

### KafkaProducerTests

| Test | Description |
|------|-------------|
| **KafkaProducer_Publish_Success** | Vérifie que le producer publie avec succès et que le message est consommable |
| **KafkaProducer_PublishMultiple_AllMessagesDelivered** | Vérifie que plusieurs messages sont publiés correctement |
| **KafkaProducer_PublishToNonExistentTopic_CreatesTopicAutomatically** | Vérifie la création automatique de topic |
| **KafkaProducer_PublishWithNullKey_UsesNullKey** | Vérifie la publication avec clé null |

### KafkaConsumerTests

| Test | Description |
|------|-------------|
| **KafkaConsumer_Consume_ProcessesMessage** | Vérifie que le consumer traite correctement les messages |
| **KafkaConsumer_Idempotence_SkipsDuplicates** | Vérifie que les messages dupliqués sont ignorés via ProcessedMessages |
| **KafkaConsumer_Retry_RetriesOnFailure** | Vérifie les retries avec exponential backoff après échec |
| **KafkaConsumer_DeadLetter_PublishesToDLTAfterMaxRetries** | Vérifie l'envoi au DLT après 3 échecs |
| **KafkaConsumer_MultipleMessages_ProcessesAll** | Vérifie le traitement de plusieurs messages |

## 🔧 KafkaTestFixture

La fixture fournit :

### Méthodes principales

```csharp
// Créer un producer
IProducer<string, string> CreateProducer()

// Créer un consumer
IConsumer<string, string> CreateConsumer(string groupId = "test-consumer-group")

// Créer un topic
Task CreateTopicAsync(string topicName, int numPartitions = 3, short replicationFactor = 1)

// Supprimer un topic
Task DeleteTopicAsync(string topicName)

// Publier un message
Task<DeliveryResult<string, string>> PublishMessageAsync(string topic, string key, string value)

// Consommer tous les messages (pour vérification)
Task<List<ConsumeResult<string, string>>> ConsumeAllMessagesAsync(string topic, TimeSpan timeout, string groupId)

// Créer un logger
ILogger<T> CreateLogger<T>()
```

### Propriétés

```csharp
string BootstrapServers  // Adresse du container Kafka
```

## 📝 Exemple d'utilisation

### Test Producer

```csharp
public class MyKafkaTests : IClassFixture<KafkaTestFixture>
{
    private readonly KafkaTestFixture _fixture;

    public MyKafkaTests(KafkaTestFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task PublishMessage_Success()
    {
        // Arrange
        var topic = "my-test-topic";
        await _fixture.CreateTopicAsync(topic);

        var producer = _fixture.CreateProducer();

        // Act
        var result = await producer.ProduceAsync(topic, new Message<string, string>
        {
            Key = "key-1",
            Value = "{\"data\": \"test\"}"
        });

        // Assert
        result.Status.Should().Be(PersistenceStatus.Persisted);

        // Cleanup
        await _fixture.DeleteTopicAsync(topic);
    }
}
```

### Test Consumer

```csharp
[Fact]
public async Task ConsumeMessage_Success()
{
    // Arrange
    var topic = "my-test-topic";
    await _fixture.CreateTopicAsync(topic);

    // Publier un message
    await _fixture.PublishMessageAsync(topic, "key-1", "{\"data\": \"test\"}");

    // Créer un consumer
    var processedMessages = new List<string>();
    var consumer = new MyTestConsumer(
        _fixture.BootstrapServers,
        topic,
        _fixture.CreateLogger<MyTestConsumer>(),
        processedMessages);

    // Act
    var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
    await consumer.StartAsync(cts.Token);

    await Task.Delay(TimeSpan.FromSeconds(3));

    // Assert
    processedMessages.Should().HaveCount(1);

    // Cleanup
    await consumer.StopAsync(CancellationToken.None);
    await _fixture.DeleteTopicAsync(topic);
}
```

## 🎯 Patterns testés

### 1. Idempotence

Le test `KafkaConsumer_Idempotence_SkipsDuplicates` vérifie :

- Publication du même message 2 fois
- Le consumer ne traite qu'une seule fois grâce à `IsMessageAlreadyProcessedAsync()`
- Utilisation de `HashSet<string>` pour tracker les MessageId

### 2. Retry avec Exponential Backoff

Le test `KafkaConsumer_Retry_RetriesOnFailure` vérifie :

- Consumer échoue 2 fois puis réussit
- Retry automatique avec délai croissant
- Message finalement traité avec succès

### 3. Dead Letter Topic (DLT)

Le test `KafkaConsumer_DeadLetter_PublishesToDLTAfterMaxRetries` vérifie :

- Consumer échoue toujours (3 tentatives)
- Message envoyé au DLT (`topic-name.DLT`)
- DLT contient métadonnées : OriginalTopic, Reason, RetryCount

### 4. Multiple Messages

Le test `KafkaConsumer_MultipleMessages_ProcessesAll` vérifie :

- Publication de 5 messages
- Tous les messages sont traités
- Aucun message perdu

## 🐳 Testcontainers

### Lifecycle

```
Test Start
    ↓
Initialize Fixture
    ↓
Start Kafka Container (5-10 secondes)
    ↓
Run Tests
    ↓
Dispose Fixture
    ↓
Stop & Remove Container
```

### Configuration Container

```csharp
_kafkaContainer = new KafkaBuilder()
    .WithImage("confluentinc/cp-kafka:7.5.0")
    .Build();
```

### Ports

Les ports sont **dynamiques** et attribués automatiquement par Testcontainers :

```csharp
var bootstrapServers = _kafkaContainer.GetBootstrapAddress();
// Exemple: localhost:32768
```

## ⚠️ Prérequis

### Docker Desktop

Les tests nécessitent **Docker Desktop** en cours d'exécution :

```bash
# Vérifier que Docker est actif
docker ps
```

### Permissions

Sur Windows, Docker Desktop doit avoir :

- WSL2 activé
- Partage de disque configuré (si Docker for Windows)

## 🚀 CI/CD

### GitHub Actions

```yaml
name: Integration Tests

on: [push, pull_request]

jobs:
  test:
    runs-on: ubuntu-latest
    
    steps:
    - uses: actions/checkout@v3
    
    - name: Setup .NET
      uses: actions/setup-dotnet@v3
      with:
        dotnet-version: '8.0.x'
    
    - name: Run Integration Tests
      run: dotnet test tests/Integration.Tests/Integration.Tests.csproj
```

### Azure DevOps

```yaml
trigger:
  - main

pool:
  vmImage: 'ubuntu-latest'

steps:
- task: UseDotNet@2
  inputs:
    version: '8.0.x'

- script: dotnet test tests/Integration.Tests/Integration.Tests.csproj
  displayName: 'Run Integration Tests'
```

## 📊 Couverture de code

```bash
dotnet test /p:CollectCoverage=true /p:CoverletOutputFormat=opencover
```

## 🔍 Debugging

### Logs Kafka

Les logs Kafka sont affichés dans la console grâce au logger :

```csharp
builder.AddConsole();
builder.SetMinimumLevel(LogLevel.Information);
```

### Inspecter le Container

Pendant l'exécution des tests, le container est accessible :

```bash
# Lister les containers actifs
docker ps | grep kafka

# Voir les logs du container
docker logs <container-id>

# Se connecter au container
docker exec -it <container-id> /bin/bash
```

### Topics créés

```bash
# Lister les topics
docker exec <container-id> kafka-topics --list --bootstrap-server localhost:9092
```

## 🛠️ Troubleshooting

### Problème : Tests timeout

**Cause :** Docker trop lent à démarrer

**Solution :**
```csharp
// Augmenter le délai d'attente
await Task.Delay(TimeSpan.FromSeconds(10));
```

### Problème : Container ne démarre pas

**Cause :** Port déjà utilisé, Docker non actif

**Solution :**
```bash
# Vérifier Docker
docker ps

# Redémarrer Docker Desktop
# Libérer les ports Kafka (9092, 9093)
```

### Problème : Tests flaky (intermittents)

**Cause :** Race conditions, timing

**Solution :**
```csharp
// Ajouter des délais stratégiques
await Task.Delay(TimeSpan.FromSeconds(3));

// Augmenter les timeouts
var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
```

## 📚 Ressources

- **Testcontainers for .NET** : https://dotnet.testcontainers.org/
- **Confluent Kafka** : https://docs.confluent.io/kafka-clients/dotnet/current/overview.html
- **xUnit** : https://xunit.net/
- **FluentAssertions** : https://fluentassertions.com/

## 📝 Best Practices

1. **Cleanup systématique** : Toujours supprimer les topics après test
2. **Timeouts généreux** : Les containers prennent du temps à démarrer
3. **Tests isolés** : Chaque test a son propre topic
4. **Consumer Groups uniques** : Éviter les conflits entre tests
5. **Logs détaillés** : Facilite le debugging

## 🎓 Exemples avancés

### Test avec Schema Registry

```csharp
// TODO: Ajouter Testcontainers.SchemaRegistry
```

### Test avec Zookeeper séparé

```csharp
// Testcontainers peut gérer Zookeeper automatiquement
```

### Test de performance

```csharp
[Fact]
public async Task KafkaProducer_HighThroughput_Handles1000MessagesPerSecond()
{
    var stopwatch = Stopwatch.StartNew();
    // Publier 1000 messages
    stopwatch.Stop();
    stopwatch.ElapsedMilliseconds.Should().BeLessThan(1000);
}
```

---

**Version :** 1.0  
**Dernière mise à jour :** 28/12/2024
