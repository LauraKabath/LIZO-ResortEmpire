// What the player can do with a building's plot. Used by the Reputation line and the purchase windows.
public enum BuildingPurchaseState
{
    Locked,        // Not enough Reputation yet.
    NotAffordable, // Unlocked, but too few Coins.
    Available,     // Can be bought now.
    Owned
}
