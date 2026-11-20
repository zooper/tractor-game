# Native Unity implementation checklist

- [x] Add roadside snow stakes in Kvarnby and Paulus Hook.
- [x] Strengthen front and rear work lights and reduce windshield tint in the loader's cab view. Exterior glass keeps its tint.

- [x] Use the existing roof light bar for the warning light; do not add another beacon housing.
- [x] Working front and rear work lights, warning light bars, and automatic reversing lights on the seven drivable vehicles. Keyboard: `U` and `Y`; `F` also toggles the warning bar on snow maps.
- [x] Loader LCD: ground speed, engine RPM, gear, tool and bucket load volume or lifted pallet/load weight when available.
- [x] Optional original snow-clearing music loop, switched with `M` or the loader's cab switch.
- [x] Physical mouse-clickable dashboard or console switches in all seven drivable vehicles for work lights, warning bar and music (same actions as the shortcuts).
- [x] Live RPM, speed and gear readouts in every drivable cab; animate the existing RPM and speed needles where fitted. Verified the displays respond while driving.
- [ ] Add dashboard or console switches for the remaining functions as they are implemented.
- [ ] Windshield wipers and snow accumulation on glass, with physical switches and keyboard shortcuts.
- [ ] Adjustable cabin heat and fan, with physical controls and shortcuts.
- [ ] Per-vehicle temperature and frost: parked machines cool gradually with engines off, heat and fan clear the glass, short vehicle swaps do not trigger instant frost. Persist the relevant state.
- [ ] Detachable front plow for the salt truck, usable while spreading.
- [x] Salt remaining and capacity displayed in the salt truck HUD.
- [ ] Salt stockpile by the depot and loader-to-truck replenishment; show remaining stock and truck load, and persist the inventory.
