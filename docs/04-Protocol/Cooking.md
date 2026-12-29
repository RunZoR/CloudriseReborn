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
