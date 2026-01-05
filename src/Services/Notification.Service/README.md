# Notification Service

Service de gestion des notifications par email pour l'architecture e-commerce.

## 🎯 Fonctionnalités

- **Email SMTP** : Envoi via MailKit (Gmail, Mailtrap)
- **Templates Razor** : 5 templates HTML responsive
- **Kafka Integration** : 4 consumers asynchrones
- **Hangfire Jobs** : Emails planifiés et différés
- **Retry Logic** : 3 tentatives automatiques
- **Audit Logging** : Historique complet

## 📧 Templates disponibles

1. **WelcomeEmail** - Email de bienvenue
2. **OrderConfirmation** - Confirmation de commande
3. **OrderShipped** - Notification d'expédition
4. **PasswordReset** - Réinitialisation mot de passe
5. **EmailVerification** - Vérification d'email

## 🔄 Kafka Topics

- `user-registered` → WelcomeEmail
- `order-created` → OrderConfirmation
- `order-shipped` → OrderShipped
- `payment-completed` → Payment receipt (TODO)

## 🔌 API Endpoints

- `POST /api/notifications/send` - Envoi manuel
- `GET /api/notifications/logs` - Historique
- `GET /api/notifications/logs/{id}` - Détails
- `POST /api/notifications/logs/{id}/retry` - Réessayer
- `GET /api/notifications/stats` - Statistiques

## ⚙️ Configuration SMTP

```json
{
  "Smtp": {
    "Host": "smtp.gmail.com",
    "Port": 587,
    "Username": "your-email@gmail.com",
    "Password": "your-app-password",
    "FromEmail": "noreply@ecom2micro.com",
    "FromName": "Ecom2Micro"
  }
}
```

## 🐳 Docker

```bash
docker-compose up notification-service
```

Port: **5007**

## 📚 Documentation complète

Voir [NOTIFICATION_SERVICE.md](./NOTIFICATION_SERVICE.md)
