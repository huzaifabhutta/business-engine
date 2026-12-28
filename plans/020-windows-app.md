# 020 Windows app and printing

Status: todo
Depends on: 018, 019
Requirements: PLT-4, PLT-6, PLT-7, RCP-8, RCP-11, RCP-12, SEC-7, SEC-8
Needs from owner: none

## Problem

A cashier needs a fast, native Windows program that works with a keyboard, touch screen, receipt printer and cash drawer.

## What to build

- WPF app containing the site node: sign-in, orders, payment, closing and reports
- Printing for 58 mm, 80 mm and A4, with QR code, logo and Urdu
- Links from ticket destinations to printers, and cash drawer opening
- A written decision on secure tablet connections

**Not in this plan:** running on real Windows (plan 022).

## Acceptance criteria

- [ ] AC-1: The app builds for x64 and ARM64 with 0 warnings, and includes .NET
- [ ] AC-2: Screen logic is separate from the windows, and its tests pass on this Mac
- [ ] AC-3: Receipt images for all three sizes, in English and Urdu, are checked by eye
- [ ] AC-4: A simulated printer that is off, out of paper or fails halfway never affects a sale
- [ ] AC-5: Tax keys are encrypted using Windows protection. This is confirmed on Windows in plan 022

## Result

_Not started._
