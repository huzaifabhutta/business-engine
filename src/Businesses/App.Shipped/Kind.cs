using App.DemoKit;
using Engine.Contracts.Modules;

namespace App.Shipped;

/// <summary>One kind of business that is inside this program.</summary>
/// <param name="Product">What people read, such as in the menu of Windows.</param>
/// <param name="Program">The name of its files and folders.</param>
/// <param name="Module">Its rules, words and pages.</param>
/// <param name="Demonstrate">Makes the invented business of a demonstration.</param>
public sealed record Kind(string Product, string Program, IModule Module, Func<DemoTime, IDemoBusiness> Demonstrate);
