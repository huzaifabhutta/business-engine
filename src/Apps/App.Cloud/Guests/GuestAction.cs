namespace App.Cloud.Guests;

/// <summary>What a phone does. Each has its own limit, so that somebody who looks at the items a lot can still order.</summary>
internal enum GuestAction
{
    /// <summary>Reads what is offered.</summary>
    Look,

    /// <summary>Asks what became of the orders. The page does so every few seconds.</summary>
    Follow,

    /// <summary>Asks what the choices would cost. The page does so after every change.</summary>
    Price,

    /// <summary>Orders, or takes an order back.</summary>
    Order,

    /// <summary>Calls the staff.</summary>
    Call,
}
