# Cooking messages

[Protocol index](../PROTOCOL.md)

| ID or exchange | Starts at | Meaning |
|---|---|---|
| 11 | Client | Interact with stove uid |
| 400 | Server | Open stove |
| 525 | Client | Ingredient tid and number, fuel 16837324 last |
| 88 | Client | One learned portion, recipe class 10 |
| 88 | Server | Result cook_recipe ID and optional title |
| 717 | Server | Recipe, total and next allowed time |
| 519 | Server | Start type 7, recipe, duration ms, text and three false flags |
| 544 | Server | Result bool, 7, recipe, false then client requests next portion |
| 502 | Client | Eat a dish: uid, location, slot |
| 567 | Server | Begin of the meal buff, as for every buff |
| 96 | Client | End the meal buff by uid |

## Pigment window

Read from the scripts of the client, none of it is built or answered by the server. The window is the client's only one with pigments and colours no clothing, see [Pigments](../03-Systems/Cooking.md#pigments).

| ID | Starts at | Meaning |
|---|---|---|
| 465 | Server | Open the window, one value (the script takes it as the NPC to stay near) |
| 18 | Client | Make a pigment: a list of up to three rows with tid and number 1 |
| 362 | Server | Success, two values, the second with tid and count of the product |
