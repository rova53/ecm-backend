# Cart Service

Microservice de gestion du panier d'achat avec Redis, HTTP client vers Catalog Service et événements Kafka.

## 🚀 Démarrage Rapide

```bash
cd backend
docker-compose up -d cart-service
```

Swagger: http://localhost:5003/swagger

## ✨ Fonctionnalités

- ✅ Stockage Redis (TTL 7 jours)
- ✅ Support paniers invités (sessionId)
- ✅ Fusion panier invité → utilisateur
- ✅ Vérification stock via Catalog Service
- ✅ Calcul automatique frais de port et taxes
- ✅ Variants produits (color, size, etc.)
- ✅ Retry policy + Circuit breaker (Polly)
- ✅ Publication événements Kafka
- ✅ Health checks

## 📡 Endpoints Principaux

```
GET    /api/cart                      # Récupérer panier
POST   /api/cart/items               # Ajouter article
PUT    /api/cart/items/{itemId}      # Modifier quantité
DELETE /api/cart/items/{itemId}      # Supprimer article
DELETE /api/cart                     # Vider panier
POST   /api/cart/merge               # Fusionner paniers
GET    /api/cart/totals              # Calculer totaux
POST   /api/cart/checkout            # Checkout (Kafka)
```

## 💰 Logique de Prix

**Frais de port:**
- Gratuit si > 50€
- 5€ standard
- 15€ express

**TVA:** 20% (France)

## 📚 Documentation

Voir [CART_SERVICE.md](../../docs/CART_SERVICE.md) pour la documentation complète.

## 🧪 Tester

```bash
# Ajouter un produit (invité)
curl -X POST "http://localhost:5003/api/cart/items?sessionId=test-123" \
  -H "Content-Type: application/json" \
  -d '{"productId": "guid", "quantity": 2}'

# Récupérer le panier
curl "http://localhost:5003/api/cart?sessionId=test-123"
```

## 🔧 Technologies

- .NET 8 Web API
- Redis (StackExchange.Redis)
- Polly (Retry + Circuit Breaker)
- Confluent.Kafka
- Newtonsoft.Json
