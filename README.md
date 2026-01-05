# Guide de Démarrage Rapide - Backend Microservices

## 🚀 Démarrage en 3 étapes

### 1. Prérequis
- Docker Desktop installé et démarré
- .NET 8 SDK (optionnel, pour développement local)
- 8 GB RAM minimum recommandé

### 2. Lancer les services
```bash
cd backend
docker-compose up -d
```

### 3. Vérifier que tout fonctionne
Attendez 2-3 minutes que tous les services démarrent, puis testez:

**API Gateway:**
```bash
curl http://localhost:5000
```

**Services individuels:**
- Identity: http://localhost:5001/swagger
- Catalog: http://localhost:5002/swagger
- Cart: http://localhost:5003/swagger
- Order: http://localhost:5004/swagger
- Payment: http://localhost:5005/swagger
- Notification: http://localhost:5006/swagger
- Config: http://localhost:5007/swagger

**Outils Admin:**
- Seq (Logs): http://localhost:5341
- Kafka UI: http://localhost:8080
- PgAdmin: http://localhost:5050 (admin@ecom2micro.com / admin)

## 📖 Tester l'API

### 1. Inscription d'un utilisateur
```bash
curl -X POST http://localhost:5000/identity/api/Auth/register \
  -H "Content-Type: application/json" \
  -d '{
    "email": "test@example.com",
    "password": "Test@1234",
    "firstName": "John",
    "lastName": "Doe",
    "tenantId": "tenant1"
  }'
```

### 2. Connexion
```bash
curl -X POST http://localhost:5000/identity/api/Auth/login \
  -H "Content-Type: application/json" \
  -d '{
    "email": "test@example.com",
    "password": "Test@1234"
  }'
```

Copiez le `token` de la réponse.

### 3. Créer un produit (avec token)
```bash
curl -X POST http://localhost:5000/catalog/api/Products \
  -H "Content-Type: application/json" \
  -H "Authorization: Bearer VOTRE_TOKEN_ICI" \
  -d '{
    "name": "iPhone 15 Pro",
    "description": "Latest iPhone model",
    "sku": "IPHONE-15-PRO",
    "price": 1199.99,
    "stockQuantity": 50,
    "categoryId": "00000000-0000-0000-0000-000000000001"
  }'
```

## 🛠️ Commandes Utiles

**Voir les logs:**
```bash
docker-compose logs -f identity-service
docker-compose logs -f catalog-service
```

**Arrêter les services:**
```bash
docker-compose down
```

**Rebuild après modifications:**
```bash
docker-compose up -d --build
```

**Supprimer volumes (ATTENTION: efface les données):**
```bash
docker-compose down -v
```

## 📚 Documentation Complète

Voir [BACKEND_ARCHITECTURE.md](./BACKEND_ARCHITECTURE.md) pour:
- Architecture détaillée
- Patterns utilisés
- Communication inter-services
- Configuration Kafka
- Sécurité
- Et plus encore...
