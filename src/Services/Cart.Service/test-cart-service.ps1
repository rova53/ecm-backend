# Script de Test du Cart Service
# Usage: .\test-cart-service.ps1

$baseUrl = "http://localhost:5003"
$guestSessionId = "test-session-" + (Get-Random)

Write-Host "🛒 Test du Cart Service" -ForegroundColor Cyan
Write-Host "Session ID: $guestSessionId" -ForegroundColor Yellow
Write-Host ""

# 1. Health Check
Write-Host "1️⃣  Health Check..." -ForegroundColor Green
try {
    $health = Invoke-RestMethod -Uri "$baseUrl/health" -Method GET
    Write-Host "✅ Service is healthy" -ForegroundColor Green
}
catch {
    Write-Host "❌ Health check failed: $_" -ForegroundColor Red
    exit 1
}

# 2. Obtenir un panier vide (devrait retourner empty)
Write-Host "`n2️⃣  Récupérer panier vide..." -ForegroundColor Green
try {
    $emptyCart = Invoke-RestMethod -Uri "$baseUrl/api/cart?sessionId=$guestSessionId" -Method GET
    Write-Host "✅ Cart vide récupéré" -ForegroundColor Green
}
catch {
    Write-Host "⚠️  Aucun panier trouvé (normal)" -ForegroundColor Yellow
}

# 3. Ajouter un article (nécessite que Catalog Service soit disponible)
Write-Host "`n3️⃣  Ajouter un article au panier..." -ForegroundColor Green
try {
    # Note: Remplacer ce GUID par un vrai product ID de votre Catalog Service
    $addItemBody = @{
        productId = "00000000-0000-0000-0000-000000000001"
        quantity  = 2
        variant   = @{
            color = "Blue"
            size  = "L"
        }
    } | ConvertTo-Json

    $addResult = Invoke-RestMethod -Uri "$baseUrl/api/cart/items?sessionId=$guestSessionId" `
        -Method POST `
        -Body $addItemBody `
        -ContentType "application/json"
    
    Write-Host "✅ Article ajouté au panier" -ForegroundColor Green
    Write-Host "   Items dans le panier: $($addResult.data.items.Count)" -ForegroundColor Cyan
}
catch {
    Write-Host "❌ Erreur ajout article: $_" -ForegroundColor Red
    Write-Host "   (Vérifiez que Catalog Service est disponible)" -ForegroundColor Yellow
}

# 4. Récupérer le panier mis à jour
Write-Host "`n4️⃣  Récupérer le panier..." -ForegroundColor Green
try {
    $cart = Invoke-RestMethod -Uri "$baseUrl/api/cart?sessionId=$guestSessionId" -Method GET
    Write-Host "✅ Panier récupéré" -ForegroundColor Green
    Write-Host "   User ID: $($cart.data.userId)" -ForegroundColor Cyan
    Write-Host "   Items: $($cart.data.items.Count)" -ForegroundColor Cyan
    
    if ($cart.data.items.Count -gt 0) {
        $firstItem = $cart.data.items[0]
        Write-Host "   Premier item:" -ForegroundColor Cyan
        Write-Host "     - ID: $($firstItem.itemId)" -ForegroundColor Gray
        Write-Host "     - Product: $($firstItem.name)" -ForegroundColor Gray
        Write-Host "     - Quantity: $($firstItem.quantity)" -ForegroundColor Gray
        Write-Host "     - Price: $($firstItem.price)€" -ForegroundColor Gray
        Write-Host "     - Subtotal: $($firstItem.subtotal)€" -ForegroundColor Gray
        
        # Sauvegarder l'itemId pour les tests suivants
        $itemId = $firstItem.itemId
        
        # 5. Calculer les totaux
        Write-Host "`n5️⃣  Calculer les totaux..." -ForegroundColor Green
        try {
            $totals = Invoke-RestMethod -Uri "$baseUrl/api/cart/totals?sessionId=$guestSessionId&shippingMethod=standard" -Method GET
            Write-Host "✅ Totaux calculés" -ForegroundColor Green
            Write-Host "   Subtotal: $($totals.data.subtotal)€" -ForegroundColor Cyan
            Write-Host "   Shipping: $($totals.data.shippingCost)€" -ForegroundColor Cyan
            Write-Host "   Tax (20%): $($totals.data.taxAmount)€" -ForegroundColor Cyan
            Write-Host "   Total: $($totals.data.total)€" -ForegroundColor Cyan
        }
        catch {
            Write-Host "❌ Erreur calcul totaux: $_" -ForegroundColor Red
        }
        
        # 6. Modifier la quantité
        Write-Host "`n6️⃣  Modifier la quantité..." -ForegroundColor Green
        try {
            $updateBody = @{
                quantity = 5
            } | ConvertTo-Json
            
            $updateResult = Invoke-RestMethod -Uri "$baseUrl/api/cart/items/$itemId`?sessionId=$guestSessionId" `
                -Method PUT `
                -Body $updateBody `
                -ContentType "application/json"
            
            Write-Host "✅ Quantité modifiée à 5" -ForegroundColor Green
        }
        catch {
            Write-Host "❌ Erreur modification quantité: $_" -ForegroundColor Red
        }
        
        # 7. Supprimer un article
        Write-Host "`n7️⃣  Supprimer l'article..." -ForegroundColor Green
        try {
            $deleteResult = Invoke-RestMethod -Uri "$baseUrl/api/cart/items/$itemId`?sessionId=$guestSessionId" -Method DELETE
            Write-Host "✅ Article supprimé" -ForegroundColor Green
        }
        catch {
            Write-Host "❌ Erreur suppression: $_" -ForegroundColor Red
        }
    }
}
catch {
    Write-Host "❌ Erreur récupération panier: $_" -ForegroundColor Red
}

# 8. Vider le panier
Write-Host "`n8️⃣  Vider le panier..." -ForegroundColor Green
try {
    $clearResult = Invoke-RestMethod -Uri "$baseUrl/api/cart?sessionId=$guestSessionId" -Method DELETE
    Write-Host "✅ Panier vidé" -ForegroundColor Green
}
catch {
    Write-Host "❌ Erreur vidage panier: $_" -ForegroundColor Red
}

Write-Host "`n✨ Tests terminés!" -ForegroundColor Cyan
Write-Host "   Consultez Swagger pour plus de détails: $baseUrl/swagger" -ForegroundColor Yellow
