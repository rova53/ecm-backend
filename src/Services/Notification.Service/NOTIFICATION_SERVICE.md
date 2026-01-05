# Notification Service - Documentation Complète

## 📋 Vue d'ensemble

Le **Notification Service** est responsable de l'envoi de notifications par email aux utilisateurs. Il consomme des événements Kafka pour envoyer des emails automatiques (bienvenue, confirmation de commande, expédition, etc.) et expose une API REST pour l'envoi manuel d'emails.

### Fonctionnalités principales

- ✅ **MailKit SMTP** : Envoi d'emails HTML avec support des pièces jointes
- ✅ **Templates Razor** : 5 templates HTML responsive prédéfinis
- ✅ **Kafka Consumers** : 4 consumers pour événements asynchrones
- ✅ **Hangfire** : Jobs différés et planifiés (rapports hebdomadaires, etc.)
- ✅ **Retry Logic** : Réessai automatique des emails échoués (max 3 tentatives)
- ✅ **Audit Log** : Historique complet des notifications envoyées

---

## 🗄️ Base de données

### Tables

#### **EmailTemplates**
| Colonne | Type | Description |
|---------|------|-------------|
| Id | Guid | Identifiant unique |
| Name | string | Nom du template (ex: "WelcomeEmail") |
| Subject | string | Sujet de l'email (supporte placeholders) |
| TemplatePath | string | Chemin du fichier .cshtml |
| Description | string | Description du template |
| IsActive | bool | Activation du template |

**Seed data** : 5 templates (WelcomeEmail, OrderConfirmation, OrderShipped, PasswordReset, EmailVerification)

#### **NotificationLogs**
| Colonne | Type | Description |
|---------|------|-------------|
| Id | Guid | Identifiant unique |
| Type | string | Type d'email (Welcome, OrderConfirmation, etc.) |
| Recipient | string | Email du destinataire |
| Subject | string | Sujet envoyé |
| Body | string | Contenu HTML (optionnel) |
| Status | string | Sent / Failed / Pending / Retrying |
| ErrorMessage | string? | Message d'erreur si échec |
| RetryCount | int | Nombre de tentatives |
| SentAt | DateTime? | Date d'envoi réussi |
| EventId | string? | ID de l'événement Kafka source |
| OrderNumber | string? | Numéro de commande (si applicable) |
| UserId | string? | ID utilisateur (si applicable) |

---

## 📧 Email Templates

### 1. WelcomeEmail.cshtml
**Trigger** : Inscription d'un nouvel utilisateur  
**Kafka Topic** : `user-registered`  
**Variables** :
```csharp
{
    "FirstName": "John",
    "LastName": "Doe",
    "Email": "john@example.com",
    "LoginUrl": "http://localhost:3000/login"
}
```

### 2. OrderConfirmationEmail.cshtml
**Trigger** : Création d'une commande  
**Kafka Topic** : `order-created`  
**Variables** :
```csharp
{
    "OrderNumber": "ORD-20241215-001",
    "OrderDate": "15/12/2024",
    "Items": [ /* Liste produits */ ],
    "Subtotal": 99.99,
    "ShippingCost": 5.00,
    "Tax": 21.00,
    "Total": 125.99,
    "ShippingAddress": "123 Main St, Paris 75001"
}
```

### 3. OrderShippedEmail.cshtml
**Trigger** : Expédition d'une commande  
**Kafka Topic** : `order-shipped`  
**Variables** :
```csharp
{
    "OrderNumber": "ORD-20241215-001",
    "TrackingNumber": "1234567890",
    "TrackingUrl": "http://tracking.carrier.com/track?code=1234567890",
    "Carrier": "Colissimo",
    "EstimatedDeliveryStart": "17/12/2024",
    "EstimatedDeliveryEnd": "20/12/2024"
}
```

### 4. PasswordResetEmail.cshtml
**Trigger** : Demande de réinitialisation mot de passe  
**API Manual** : `POST /api/notifications/send`  
**Variables** :
```csharp
{
    "ResetUrl": "http://localhost:3000/reset-password?token=abc123",
    "VerificationCode": "ABC123",
    "ExpiryMinutes": 60
}
```

### 5. EmailVerificationEmail.cshtml
**Trigger** : Vérification d'email  
**API Manual** : `POST /api/notifications/send`  
**Variables** :
```csharp
{
    "VerificationUrl": "http://localhost:3000/verify?token=xyz789",
    "VerificationCode": "XYZ789"
}
```

---

## 🔄 Kafka Consumers

### Configuration commune
```json
{
    "GroupId": "notification-service-group",
    "BootstrapServers": "kafka:9092",
    "AutoOffsetReset": "Earliest",
    "EnableAutoCommit": false,
    "MaxPollIntervalMs": 300000
}
```

### Consumers implémentés

| Consumer | Topic | Template | Description |
|----------|-------|----------|-------------|
| **UserRegisteredEventConsumer** | `user-registered` | WelcomeEmail | Email de bienvenue aux nouveaux utilisateurs |
| **OrderCreatedEventConsumer** | `order-created` | OrderConfirmation | Confirmation de commande avec détails |
| **OrderShippedEventConsumer** | `order-shipped` | OrderShipped | Notification d'expédition avec tracking |
| **PaymentCompletedEventConsumer** | `payment-completed` | *(TODO)* | Reçu de paiement avec PDF |

**Note** : Tous les consumers utilisent le **commit manuel** après traitement réussi pour garantir l'exactitude.

---

## 🛠️ Services

### EmailService
```csharp
Task<bool> SendEmailAsync(string to, string subject, string body, List<AttachmentDto>? attachments = null);
Task<bool> SendTemplatedEmailAsync(string to, string templateName, Dictionary<string, object> data);
Task<bool> SendWithRetryAsync(Guid notificationLogId);
```

**Fonctionnalités** :
- Envoi SMTP via MailKit
- Support des pièces jointes
- Logging dans NotificationLogs
- Retry automatique (max 3 tentatives)

### TemplateService
```csharp
Task<string> RenderTemplateAsync(string templateName, Dictionary<string, object> data);
Task<string> GetSubjectAsync(string templateName, Dictionary<string, object> data);
```

**Fonctionnalités** :
- Rendu des templates Razor avec RazorLight
- Remplacement des placeholders dans les sujets
- Fallback en cas d'erreur de template

---

## 🔌 API Endpoints

### **POST** `/api/notifications/send`
Envoyer un email manuellement (admin uniquement)

**Request Body** :
```json
{
    "to": "customer@example.com",
    "templateName": "PasswordReset",
    "data": {
        "ResetUrl": "http://localhost:3000/reset?token=abc",
        "VerificationCode": "ABC123",
        "ExpiryMinutes": 60
    }
}
```

**Response** :
```json
{
    "success": true,
    "message": "Email sent successfully",
    "data": true
}
```

---

### **GET** `/api/notifications/logs?page=1&pageSize=20&status=Sent&recipient=john@example.com`
Récupérer l'historique des notifications

**Query Parameters** :
- `page` : Numéro de page (défaut: 1)
- `pageSize` : Taille de page (défaut: 20)
- `status` : Filtrer par statut (Sent, Failed, Pending, Retrying)
- `recipient` : Filtrer par email destinataire

**Response** :
```json
{
    "success": true,
    "data": {
        "items": [
            {
                "id": "guid",
                "type": "WelcomeEmail",
                "recipient": "john@example.com",
                "subject": "Welcome to Ecom2Micro!",
                "status": "Sent",
                "createdAt": "2024-12-15T10:30:00Z"
            }
        ],
        "page": 1,
        "pageSize": 20,
        "totalCount": 150,
        "totalPages": 8
    }
}
```

---

### **GET** `/api/notifications/logs/{id}`
Récupérer les détails d'un log

**Response** :
```json
{
    "success": true,
    "data": {
        "id": "guid",
        "type": "OrderConfirmation",
        "recipient": "customer@example.com",
        "subject": "Order Confirmation - ORD-20241215-001",
        "status": "Sent",
        "retryCount": 0,
        "sentAt": "2024-12-15T12:45:00Z",
        "createdAt": "2024-12-15T12:45:00Z"
    }
}
```

---

### **POST** `/api/notifications/logs/{id}/retry`
Réessayer l'envoi d'un email échoué

**Response** :
```json
{
    "success": true,
    "message": "Email retried successfully",
    "data": true
}
```

---

### **GET** `/api/notifications/stats`
Statistiques des notifications

**Response** :
```json
{
    "success": true,
    "data": {
        "totalSent": 1250,
        "totalFailed": 45,
        "totalPending": 12,
        "totalRetrying": 3,
        "total": 1310
    }
}
```

---

## ⚙️ Configuration SMTP

### Gmail App Password
1. Activer la validation en 2 étapes : https://myaccount.google.com/security
2. Générer un mot de passe d'application : https://myaccount.google.com/apppasswords
3. Utiliser ce mot de passe dans `appsettings.json` :

```json
{
    "Smtp": {
        "Host": "smtp.gmail.com",
        "Port": 587,
        "Username": "your-email@gmail.com",
        "Password": "your-16-char-app-password",
        "FromEmail": "noreply@ecom2micro.com",
        "FromName": "Ecom2Micro",
        "EnableSsl": true
    }
}
```

### Alternative : Mailtrap (Test)
```json
{
    "Smtp": {
        "Host": "smtp.mailtrap.io",
        "Port": 2525,
        "Username": "your-mailtrap-username",
        "Password": "your-mailtrap-password",
        "FromEmail": "test@ecom2micro.com",
        "FromName": "Ecom2Micro Test"
    }
}
```

---

## 🎨 Hangfire Dashboard

Accessible sur : **http://localhost:5007/hangfire**

**Fonctionnalités** :
- Voir les jobs en cours, réussis, échoués
- Planifier des jobs récurrents (ex: rapports hebdomadaires)
- Monitorer les performances

**Jobs planifiés potentiels** :
```csharp
// Dans Program.cs ou StartupJobs.cs
RecurringJob.AddOrUpdate(
    "weekly-newsletter",
    () => SendWeeklyNewsletter(),
    Cron.Weekly(DayOfWeek.Monday, 9, 0));
```

---

## 🐳 Docker Compose

Ajout nécessaire dans `docker-compose.yml` :

```yaml
notification-service:
  build:
    context: ./backend/src/Services/Notification.Service
    dockerfile: Dockerfile
  ports:
    - "5007:8080"
  environment:
    - ASPNETCORE_ENVIRONMENT=Development
    - ConnectionStrings__NotificationDb=Host=postgres;Database=notificationdb;Username=postgres;Password=postgres
    - Kafka__BootstrapServers=kafka:9092
    - Smtp__Host=smtp.gmail.com
    - Smtp__Port=587
    - Smtp__Username=${SMTP_USERNAME}
    - Smtp__Password=${SMTP_PASSWORD}
  depends_on:
    - postgres
    - kafka
  networks:
    - ecom2micro-network
```

**Variables d'environnement** :
Créer un fichier `.env` à la racine :
```
SMTP_USERNAME=your-email@gmail.com
SMTP_PASSWORD=your-16-char-app-password
```

---

## 🧪 Tests manuels

### 1. Envoyer un email de bienvenue
```bash
curl -X POST http://localhost:5007/api/notifications/send \
  -H "Content-Type: application/json" \
  -H "Authorization: Bearer YOUR_JWT_TOKEN" \
  -d '{
    "to": "test@example.com",
    "templateName": "WelcomeEmail",
    "data": {
        "FirstName": "John",
        "LastName": "Doe",
        "Email": "test@example.com",
        "LoginUrl": "http://localhost:3000/login"
    }
}'
```

### 2. Récupérer les logs
```bash
curl http://localhost:5007/api/notifications/logs?page=1&pageSize=10 \
  -H "Authorization: Bearer YOUR_JWT_TOKEN"
```

### 3. Statistiques
```bash
curl http://localhost:5007/api/notifications/stats \
  -H "Authorization: Bearer YOUR_JWT_TOKEN"
```

### 4. Tester un consumer Kafka
```bash
# Publier un événement user-registered
docker exec -it kafka kafka-console-producer \
  --bootstrap-server localhost:9092 \
  --topic user-registered

# Entrer ce JSON:
{"UserId":"test-123","Email":"test@example.com","FirstName":"John","LastName":"Doe","RegisteredAt":"2024-12-15T10:30:00Z"}
```

---

## 📊 Monitoring

### Health Check
```bash
curl http://localhost:5007/health
```

### Logs Serilog
Les logs sont écrits dans :
- Console (structured JSON)
- Fichiers : `logs/notification-service-{Date}.txt`

### Métriques Hangfire
- Jobs exécutés : Dashboard Hangfire
- Temps d'exécution moyen
- Taux d'échec

---

## 🚀 Prochaines étapes

1. **Implémenter PaymentCompletedEventConsumer** : Générer PDF de reçu et l'attacher
2. **Jobs Hangfire récurrents** :
   - Newsletter hebdomadaire
   - Rappels de panier abandonné
   - Emails promotionnels planifiés
3. **Templates supplémentaires** :
   - Panier abandonné
   - Demande d'avis produit
   - Confirmation de livraison
4. **Notifications SMS** : Intégration Twilio pour notifications critiques
5. **Push Notifications** : Firebase Cloud Messaging pour mobile

---

## 📝 Notes importantes

- **Sécurité** : Ne jamais commit les credentials SMTP dans Git
- **Rate Limiting** : Respecter les limites SMTP (Gmail: 500 emails/jour pour compte gratuit)
- **Idempotence** : Les consumers Kafka utilisent commit manuel pour éviter duplications
- **Templates** : Tester les templates Razor localement avant déploiement
- **Retry Logic** : Max 3 tentatives espacées de 5 minutes
- **GDPR** : Logs d'emails doivent être purgés après X mois (implémenter job Hangfire)

---

**Version** : 1.0  
**Dernière mise à jour** : 15/12/2024
