# assembly_nodes.md — узлы MarkII_X100_assembly.glb

Стилизованная модель Toyota Mark II X100 (2.5 Grande, 1996–1998), построенная вручную. Это не точная копия автомобиля. Все оси и углы — оценка.

## Системы координат
- STL и parts.txt: мм; X вперёд, Y влево, Z вверх; начало координат на земле, в середине базы, на оси симметрии.
- GLB и OBJ: м; +Y вверх, −Z вперёд, +X вправо. Преобразование: gx = −0,001·Y, gy = 0,001·Z, gz = −0,001·X (det = +1). Направление оси переводится так же, без масштаба: (dx, dy, dz) автомобиля → (−dy, dz, −dx) glTF. Знак угла при этом сохраняется.
- У узлов есть только translation, без rotation и scale. Translation равна положению pivot (у вложенных узлов — относительно родителя). Вершины меша заданы относительно pivot, поэтому поворот узла в движке идёт вокруг оси петли или оси вращения.

## Дерево узлов (135 узлов, 119 мешей; один mesh на узел)
Отметка «(группа)» — пустой узел без меша. Pivot показан там, где translation ≠ 0.

- Car (группа)
  - Body (группа)
    - Body_Shell
    - Glass_Windshield
    - Glass_Rear
    - Glass_Quarter_L
    - Glass_Quarter_R
    - Bumper_Front
    - Bumper_Rear
    - Grille
    - Headlight_L
    - Headlight_R
    - Taillight_L
    - Taillight_R
  - Hood  pivot (0.0, 0.978, -0.78) м
  - Trunk_Lid  pivot (0.0, 1.0, 1.6) м
    - Taillight_Inner_L
    - Taillight_Inner_R
    - Trunk_Garnish
  - Door_FL  pivot (-0.862, 0.63, -0.765) м
    - Glass_Door_FL
    - Mirror_L
  - Door_FR  pivot (0.862, 0.63, -0.765) м
    - Glass_Door_FR
    - Mirror_R
  - Door_RL  pivot (-0.88, 0.63, 0.336) м
    - Glass_Door_RL
  - Door_RR  pivot (0.88, 0.63, 0.336) м
    - Glass_Door_RR
  - Wheel_FL (группа)  pivot (-0.7425, 0.3173, -1.365) м
    - WheelSpin_FL (группа)
      - Tire_FL
      - Wheel_Rim_FL
      - Brake_Disc_FL
      - Hub_FL
    - Caliper_FL
  - Wheel_FR (группа)  pivot (0.7425, 0.3173, -1.365) м
    - WheelSpin_FR (группа)
      - Tire_FR
      - Wheel_Rim_FR
      - Brake_Disc_FR
      - Hub_FR
    - Caliper_FR
  - Wheel_RL (группа)  pivot (-0.7475, 0.3173, 1.365) м
    - WheelSpin_RL (группа)
      - Tire_RL
      - Wheel_Rim_RL
      - Brake_Disc_RL
      - Hub_RL
    - Caliper_RL
  - Wheel_RR (группа)  pivot (0.7475, 0.3173, 1.365) м
    - WheelSpin_RR (группа)
      - Tire_RR
      - Wheel_Rim_RR
      - Brake_Disc_RR
      - Hub_RR
    - Caliper_RR
  - Engine (группа)
    - AC_Compressor  pivot (-0.2, 0.33, -1.706) м
    - Air_Filter_Box
    - Alternator  pivot (-0.215, 0.54, -1.706) м
    - Battery
    - Battery_TerminalMinus
    - Battery_TerminalPlus
    - Battery_Tray
    - Belt
    - Brake_Booster
    - Brake_Fluid_Reservoir
    - CoilPack
    - Cooling_Fan  pivot (0.0, 0.505, -1.8265) м
    - Crankshaft_Pulley  pivot (0.0, 0.38, -1.706) м
    - Cylinder_Head
    - Engine_Block
    - Engine_Mount_L
    - Engine_Mount_R
    - Exhaust_Manifold
    - Expansion_Tank
    - Fan_Shroud
    - Fuse_Box
    - Intake_Manifold
    - Intake_Pipe
    - Master_Cylinder
    - Oil_Pan
    - PowerSteering_Pump  pivot (0.175, 0.59, -1.706) м
    - PowerSteering_Reservoir
    - Radiator
    - Radiator_Hose_Lower
    - Radiator_Hose_Upper
    - Starter
    - Throttle_Body
    - Valve_Cover
    - Washer_Fluid_Tank
  - Drivetrain (группа)
    - Gearbox
    - Driveshaft
    - Rear_Differential
    - Axle_Shaft_L  pivot (-0.4335, 0.3173, 1.365) м
    - Axle_Shaft_R  pivot (0.4335, 0.3173, 1.365) м
  - Suspension (группа)
    - Control_Arm_FL_Lower
    - Control_Arm_FL_Upper
    - Control_Arm_FR_Lower
    - Control_Arm_FR_Upper
    - Knuckle_FL
    - Knuckle_FR
    - Rear_Suspension_Arms_L
    - Rear_Suspension_Arms_R
    - Shock_FL
    - Shock_FR
    - Shock_RL
    - Shock_RR
    - Spring_FL
    - Spring_FR
    - Spring_RL
    - Spring_RR
    - Stabilizer_Front
    - Steering_Column
    - Steering_Rack
    - Subframe_Front
    - Tie_Rod_L
    - Tie_Rod_R
  - Exhaust (группа)
    - Exhaust_Front_Pipe
    - Catalytic_Converter
    - Muffler_Mid
    - Muffler_Rear
  - FuelTank (группа)
    - Fuel_Tank
  - Interior (группа)
    - Dashboard
    - SteeringWheel  pivot (0.37, 0.815, -0.43) м
    - Seat_FL
    - Seat_FR
    - Seat_RearBench
    - Floor_Console

Отступления от схемы из задания:
- Зеркала Mirror_L/R лежат под Door_FL/FR, а не под Body: в hinges.py (ATTACHED) они крепятся к двери и открываются вместе с ней.
- Steering_Column находится в Suspension, рядом с рейкой.
- Добавлены группы WheelSpin_XX: в них то, что крутится с колесом (шина, диск, тормозной диск, ступица). Суппорт Caliper_XX остаётся в Wheel_XX и не крутится.

## Оси вращения и допустимые углы (оценка)

| Узел | Точка оси, мм (авто) | Pivot, м (glTF) | Ось авто → ось glTF | Углы |
|---|---|---|---|---|
| Hood | (780, 0, 978) | (0, 0,978, −0,780) | +Y → (−1, 0, 0) | 0 … −60° (открыт при −60°) |
| Trunk_Lid (+Taillight_Inner_L/R, Trunk_Garnish) | (−1600, 0, 1000) | (0, 1,000, 1,600) | +Y → (−1, 0, 0) | 0 … +65° |
| Door_FL (+Glass_Door_FL, Mirror_L) | (765, 862, z) | (−0,862, 0,630, −0,765) | +Z → (0, 1, 0) | 0 … −65° |
| Door_FR (+Glass_Door_FR, Mirror_R) | (765, −862, z) | (0,862, 0,630, −0,765) | +Z → (0, 1, 0) | 0 … +65° |
| Door_RL (+Glass_Door_RL) | (−336, 880, z) | (−0,880, 0,630, 0,336) | +Z → (0, 1, 0) | 0 … −65° |
| Door_RR (+Glass_Door_RR) | (−336, −880, z) | (0,880, 0,630, 0,336) | +Z → (0, 1, 0) | 0 … +65° |
| WheelSpin_FL/FR | (1365, ±742,5, 317,25) | (∓0,7425, 0,3173, −1,365) | +Y → (−1, 0, 0) | без ограничений |
| WheelSpin_RL/RR | (−1365, ±747,5, 317,25) | (∓0,7475, 0,3173, 1,365) | +Y → (−1, 0, 0) | без ограничений |
| SteeringWheel | (430, −370, 815) | (0,370, 0,815, −0,430) | (−0,809, −0,069, 0,583) → (0,069, 0,583, 0,809) | ±540° (1,5 оборота, оценка) |
| Cooling_Fan | (1826,5, 0, 505) | (0, 0,505, −1,8265) | +X → (0, 0, −1) | без ограничений |
| Crankshaft_Pulley | (1706, 0, 380) | (0, 0,380, −1,706) | +X → (0, 0, −1) | без ограничений |
| AC_Compressor | (1706, 200, 330) | (−0,200, 0,330, −1,706) | +X → (0, 0, −1) | без ограничений |
| Alternator | (1706, 215, 540) | (−0,215, 0,540, −1,706) | +X → (0, 0, −1) | без ограничений |
| PowerSteering_Pump | (1706, −175, 590) | (0,175, 0,590, −1,706) | +X → (0, 0, −1) | без ограничений |
| Axle_Shaft_L/R | на оси задних колёс | (∓0,4335, 0,3173, 1,365) | +Y → (−1, 0, 0) | без ограничений |

У дверей ось вертикальная, поэтому z pivot выбран посередине петель (z 380–880 → 630). Это не меняет поворот.

Поворот передних колёс при рулении: ось кингпина идёт от нижней шаровой (1365, ±697, 195) к верхней (1365, ±612, 650) мм. В glTF это (∓0,697, 0,195, −1,365) → (∓0,612, 0,650, −1,365). Отдельного узла для руления нет. В Unity нужно создать пустой объект на этой оси и положить в него Wheel_FL и Knuckle_FL (справа так же). Ход ±35° — оценка.

Открытые положения (капот −60°, багажник +65°, каждая дверь ±65° по отдельности) проверены грубой проверкой пересечений в assembly_report.md. Промежуточные углы не проверялись.

## Группы для объединения статичных частей в Unity (рекомендация)
- Body_Static: все дочерние узлы Body (кузов, неподвижные стёкла, бамперы, решётка, фары, фонари). Один материал на подгруппу; стёкла лучше держать отдельно (прозрачный материал).
- Двери, капот и крышку багажника не объединять: каждый узел вместе со своими дочерними объектами остаётся отдельным подвижным объектом.
- Engine_Static: всё в Engine, кроме Cooling_Fan, Crankshaft_Pulley, Alternator, PowerSteering_Pump, AC_Compressor (они крутятся) и Belt (его можно анимировать отдельно). Если вращение шкивов не нужно, можно объединить всё.
- Chassis_Static: Drivetrain (без Axle_Shaft_L/R и Driveshaft, если их крутить), Suspension (без Knuckle_*, Tie_Rod_*, Steering_Rack, если делать руление), Exhaust, FuelTank.
- Interior_Static: Dashboard, Seat_FL, Seat_FR, Seat_RearBench, Floor_Console. SteeringWheel держать отдельно.
- Колёса: WheelSpin_XX объединить внутри себя (4 меша → 1), Caliper_XX оставить отдельно.
