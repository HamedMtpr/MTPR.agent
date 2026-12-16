# Loyalty program

This is the handbook of the loyalty program of the shop.

## Membership

Every customer with an account is a member. A member is in one of three tiers: `basic`, `silver` and `gold`.
A member moves up a tier after twelve months with at least six orders.

## Points for an order

An order earns points by these rules:

- The base points are 1 point for every full 10 units of the amount of the order. An amount of 95 gives 9 base points.
- An order with an amount below 20 units earns no points at all.
- Silver members get 25 % on top of the base points, and gold members 50 %. The bonus is applied to the base points,
  and the result is rounded down to whole points. Basic members get the base points.
- A tier that the program does not know is an error. The calculation refuses it with an `ArgumentException`.

## Redeeming points

A member redeems points at the checkout. 100 points are worth 5 units, and at most half of an order is paid with points.
