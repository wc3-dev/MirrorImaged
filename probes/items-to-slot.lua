-- UnitAddItemToSlotById to a slot out of range and a taken one, with the items on the ground counted, and UnitDropItemSlot to
-- one out of range and of an item on the ground.
-- The calls, the places and the map (three slots, one a computer) are those of the facts check's probe of 11-28, which the
-- game's lines come from.
local id = FourCC
local h = CreateUnit(Player(0), id("Hpal"), -1500, -1300, 0)
local ra = UnitAddItemById(h, id("ratc"))
local function near(x, y, r)
  local n = 0
  EnumItemsInRect(Rect(x - r, y - r, x + r, y + r), nil, function() n = n + 1 end)
  return n
end
out("items near before " .. near(-1500, -1300, 400))
out("AddItemToSlotById slot 6 " .. tostring(UnitAddItemToSlotById(h, id("phea"), 6)) .. " near " .. near(-1500, -1300, 400))
out("AddItemToSlotById slot -1 " .. tostring(UnitAddItemToSlotById(h, id("phea"), -1)) .. " near " .. near(-1500, -1300, 400))
out("AddItemToSlotById taken slot 0 " .. tostring(UnitAddItemToSlotById(h, id("phea"), 0)) .. " near " .. near(-1500, -1300, 400))
out("DropItemSlot to 6 " .. tostring(UnitDropItemSlot(h, ra, 6)))
out("DropItemSlot to -1 " .. tostring(UnitDropItemSlot(h, ra, -1)))
out("DropItemSlot ground item " .. tostring(UnitDropItemSlot(h, CreateItem(id("phea"), 0, 0), 2)))
done()
