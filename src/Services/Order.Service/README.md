# 📦 Order Service

Microservice de gestion des commandes et adresses pour l'architecture e-commerce Ecom2Micro.

## 🚀 Fonctionnalités

- ✅ Création de commandes depuis le panier (intégration Cart Service)
- ✅ Gestion des adresses de livraison et facturation
- ✅ Vérification du stock en temps réel (Catalog Service)
- ✅ Workflow complet: Pending → Confirmed → Shipped → Delivered
- ✅ Génération automatique de numéros de commande (ORD-YYYYMMDD-XXX)
- ✅ Consumers Kafka (cart-checkout, payment-completed)
- ✅ Producer Kafka (order-created, order-shipped)
- ✅ Traitement idempotent des événements
- ✅ HTTP Clients résilients (Polly: retry + circuit breaker)
- ✅ Architecture CQRS avec MediatR
- ✅ Seed data avec 5 adresses de test

## 📡 API Endpoints

### Commandes (7 endpoints)
- `POST /api/orders` - Créer une commande
- `GET /api/orders` - Liste des commandes (pagination)
- `GET /api/orders/{id}` - Détail d'une commande
- `PUT /api/orders/{id}/cancel` - Annuler une commande
- `GET /api/orders/{id}/track` - Suivi de commande
- `GET /api/orders/{id}/invoice` - Télécharger la facture

### Adresses (5 endpoints)
- `GET /api/addresses` - Liste des adresses
- `POST /api/addresses` - Créer une adresse
- `PUT /api/addresses/{id}` - Mettre à jour une adresse
- `DELETE /api/addresses/{id}` - Supprimer une adresse
- `PUT /api/addresses/{id}/default` - Définir comme adresse par défaut

## 🎯 Événements Kafka

### Producer
- **order-created** → Payment Service
- **order-shipped** → Notification Service

### Consumer
- **cart-checkout** (Consumer Group: order-service-group)
- **payment-completed** (Consumer Group: order-service-group)

## 🔧 Configuration

### Ports
- **HTTP:** 5004
- **PostgreSQL:** 5435
- **Swagger:** http://localhost:5004/swagger

### Services externes
- **Cart Service:** http://cart-service
- **Catalog Service:** http://catalog-service
- **Kafka:** kafka:9092
- **Redis:** redis:6379

## 📦 Modèles

### Order
```json
{
  "orderNumber": "ORD-20241227-001",
  "status": "Pending|Confirmed|Shipped|Delivered|Cancelled",
  "paymentStatus": "Pending|Completed|Failed|Refunded",
  "subtotal": 259.98,
  "shippingCost": 5.00,
  "taxAmount": 52.00,
  "total": 316.98,
  "trackingNumber": "TRK-20241227-ABC123"
}
```

### Address
```json
{
  "type": "Shipping|Billing|Both",
  "firstName": "Jean",
  "lastName": "Dupont",
  "street": "123 Rue de la Paix",
  "city": "Paris",
  "zipCode": "75001",
  "country": "France",
  "isDefault": true
}
```

## 🛡️ Résilience

### Polly Policies
- **Retry:** 3 tentatives avec délai exponentiel
- **Circuit Breaker:** Ouvre après 5 échecs, reste ouvert 30s

### Idempotence
- Table `ProcessedMessages` pour tracer les MessageIds Kafka
- Auto-commit: false (commit manuel après succès)

## 🧪 Tests rapides

```powershell
# Health check
curl http://localhost:5004/health

# Créer une commande (nécessite token JWT)
curl -X POST http://localhost:5004/api/orders `
  -H "Authorization: Bearer YOUR_TOKEN" `
  -H "Content-Type: application/json" `
  -d '{
    "shippingAddressId": "address-uuid",
    "billingAddressId": "address-uuid",
    "paymentMethod": "CreditCard"
  }'

# Liste des commandes
curl http://localhost:5004/api/orders?page=1&pageSize=10 `
  -H "Authorization: Bearer YOUR_TOKEN"

# Suivi de commande
curl http://localhost:5004/api/orders/{orderId}/track `
  -H "Authorization: Bearer YOUR_TOKEN"
```

## 🏗️ Architecture CQRS

### Commands
- `CreateOrderCommand` → CreateOrderHandler
- `CancelOrderCommand` → CancelOrderHandler

### Queries
- `GetOrdersQuery` → GetOrdersHandler
- `GetOrderByIdQuery` → GetOrderByIdHandler

## 📚 Documentation complète

Voir [ORDER_SERVICE.md](../../../docs/ORDER_SERVICE.md) pour:
- Workflow détaillé de création de commande
- Schémas Kafka complets
- Scripts de test avancés
- Configuration Polly
- Seed data

## 🚀 Démarrage

```powershell
# Avec Docker Compose
docker-compose up order-service

# Migrations
dotnet ef database update

# Run en local
dotnet run --project Order.Service.csproj
```

---

**Stack:** .NET 8, EF Core, MediatR, Polly, Kafka, PostgreSQL, Redis