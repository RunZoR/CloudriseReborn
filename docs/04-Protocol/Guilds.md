# Guilds messages

[Protocol index](../PROTOCOL.md)

| ID or exchange | Starts at | Meaning |
|---|---|---|
| 554 | Client | Create for 10000 silver |
| 534 / 56 | Client | Invite by character ID or name |
| 433 | Client | Inviter ID, 0 to accept or 1 to decline, prompt ID. Accepting sends only this, the button for no sends 104 with the prompt ID instead |
| 37 / 450 | Client | Apply, or decide: applicant ID, 0 to accept or 1 to decline |
| 470 / 20 / 155 | Client | Leave, remove or transfer to rank 2 |
| 539 / 55 | Client | Rank or note up to 20 characters |
| 340 | Client | Rank rights bitmap |
| 119 | Client | Ten rank names and positions |
| 60 / 36 / 133 | Client | Announcement 130, recruitment 100, play style |
| 288 / 75 | Client | List 15 per page or search |
| 351 / 383 | Client | Buy or recommend weekly skill |
| 107 | Client | Next week task category |
| 398 | Client | Bag to bank, page, slot, expected uid/count, optional quantity |
| 176 | Client | Withdraw with expected uid/count, destination -1 for any |
| 148 | Client | Move, split, merge or swap with both expected states |
| 33 / 12 | Client | Page rights bits 1 deposit, 2 withdraw or close |
| 675 | Server | Open guild office with NPC UID after interaction 11 |
| 683 | Server | Own guild. The client later only changes fields that were there from the beginning, so send all of them |
| 161 | Server | Members |
| 193 | Server | Clear state |
| 180 / 568 / 511 | Server | Membership events |
| 350 / 118 / 332 | Server | Roster changes |
| 552 | Server | Member update |
| 649 / 436 | Server | Guild fields or ranks |
| 390 / 510 / 463 | Server | Applications |
| 648 / 26 | Server | Application or invitation |
| 481, then 782 | Server | Leadership transfer |
| 127 / 787 | Server | Experience and level |
| 210 / 652 | Server | Skills |
| 530 / 112 | Server | Recommendations |
| 188 | Server | Weekly tasks |
| 107 / 276 / 317 / 691 | Server | Progress, activity and rewards |
| 285, 295 / 389 | Server | Bank open and updates |
| 599 / 79 | Server | Pages and permissions |
| 302 / 175 | Server | List and search |
| 656 / 569 | Server | Invite prompt |

Rights use bit 1 shifted by permission number. IDs 1–10 cover ranks, applications, removal, speech, announcements, recruitment, notes, skills, land and events. Check relative rank for 1, 3 and 7. daily_exp is remaining XP allowance, vitality is tokens. round_vitality packs the week in the upper 16 bits. Properties 106 and 107 hold guild ID and name. The bank UI closes at 5 m.
