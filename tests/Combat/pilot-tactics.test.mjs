import test from 'node:test';
import assert from 'node:assert/strict';
import { createSim, spawn, DT } from '../combat-sim.mjs';
import { AI_update as ai, AI_resync as resync } from '../../build/Game/Combat/AI.js';
import { AsteroidFieldModule_add as rock } from '../../build/Engine/Physics/AsteroidField.js';
import { Vec3 } from '../../build/Engine/Math/Math3D.js';
import { create, observe, apply } from '../../build/Game/Combat/PilotTactics.js';
import { targetPanel } from '../../build/UI/Hud/HudContacts.js';
import { simulate } from '../../src/UI/lab-run.js';

const offensive = 1, defensive = 2, adaptive = 3;
const z = x => new Vec3(0,0,x);
const action = plan => plan.Move.cases()[plan.Move.tag];
function setup(slot=0) {
  const sim = createSim();
  const ship = spawn(sim,slot,1,z(190));
  const {world,brains} = sim, brain = brains[slot], target = world.Player;
  ship.Velocity = z(-40);
  target.Velocity = z(-35);
  // Hold a fixed separation to compare decisions independently of the flight model.
  function think(ticks) {
    for (let i=0; i<ticks; i++) {
      ai(world,brains,DT);
      world.Time+=DT;
    }
  }
  return {ship,target,world,brains,brain,think};
}

test('campaign scouts close or keep distance on the same tail, giving up pursuit on a turn', () => {
  const hunter = setup(1), guard = setup(2), reader = setup();
  for (const s of [hunter,guard,reader]) s.think(150);
  assert.ok(hunter.ship.Controls.Throttle > guard.ship.Controls.Throttle);
  assert.equal(action(hunter.brain.Tactics),'Pursue');
  assert.equal(action(guard.brain.Tactics),'Free');
  assert.equal(action(reader.brain.Tactics),'Pursue');
  assert.ok(reader.ship.Controls.Boost);
  reader.target.YawRate = 0.6;
  reader.think(6);
  assert.equal(action(reader.brain.Tactics),'Free');
  assert.equal(reader.ship.Controls.Boost,false);
  resync(hunter.world,hunter.brains);
  assert.equal(action(hunter.brain.Tactics),'Free');
  assert.equal(hunter.brain.Tactics.Target,undefined);
});

test('rank changes how long a pilot confirms a pursuit or a fast head-on approach',()=>{
  for(const [style,speed,move,times] of [
    [offensive,-35,'Pursue',[1.2,1.0,0.7]],
    [defensive,90,'OpenRange',[0.7,0.5,0.35]]
  ]){
    for(const [rank,skill] of [0.08,0.5,0.97].entries()){
      const {world,ship,target}=setup();
      const plan=create();
      target.Velocity=z(speed);
      let ticks=0;
      while(action(plan)==='Free' && ticks<60){
        observe(plan,style,world,ship,target,1,1/30,skill);
        world.Time=++ticks/30;
      }
      assert.equal(action(plan),move);
      assert.ok(Math.abs(world.Time-times[rank])<=1/30+1e-8);
    }
  }
});

test('a recruit remembers two recent turns but loses the pattern sooner than an experienced pilot',()=>{
  for(const [skill,gap,expected] of [[0.08,3,'Cut'],[0.08,7,'Free'],[0.5,7,'Cut'],[0.97,13,'Free']]){
    const {world,ship,target}=setup(), plan=create();
    target.Velocity=z(0); // Keep the straight segment from triggering pursuit and its cooldown.
    for(const [rate,ticks] of [[1,15],[0,gap*30],[1,15]]){
      target.YawRate=rate;
      for(let i=0;i<ticks;i++){
        observe(plan,adaptive,world,ship,target,1,1/30,skill);
        world.Time+=1/30;
      }
    }
    assert.equal(action(plan),expected);
  }
});

test('a defensive pilot breaks laterally against a sustained rush but keeps a safe firing solution', () => {
  for (const [style,speed,firing,shield,expected] of [
    [offensive,90,false,12,false], [defensive,36,false,12,false],
    [defensive,90,false,12,true], [adaptive,90,true,12,false], [adaptive,90,true,3,true],
  ]) {
    const {ship,target,world,brain} = setup();
    target.Velocity = z(speed);
    ship.Controls.Fire = firing;
    ship.Shield = shield;
    const plan = brain.Tactics;
    const watch = () => observe(plan,style,world,ship,target,1,1/30,brain.Skill);
    for (let i=0; i<12; i++) watch();
    assert.equal(action(plan),'Free');
    for (let i=0; i<6; i++) watch();
    assert.equal(action(plan),expected?'OpenRange':'Free');
    if (expected) {
      const direction = apply(plan,style,ship,target);
      assert.ok(Math.abs(direction.X)>0.8 && direction.Z>0);
      const text=[];
      targetPanel({save(){},restore(){},fillRect(){},fillText(t){text.push(t);}},
        {X:0,Y:0,W:250,H:104},ship,brain,190,0,false);
      assert.equal(text.at(-1),'SCHAFFT ABSTAND');
    }
  }
});

test('repeated turns require the same visible opponent, functional sensors and recent observations', () => {
  for (const gap of ['none','timeout','cover','sensors','swap']) {
    const {world,ship,target} = setup();
    const plan = create();
    function fly(p,rate,ticks) {
      p.YawRate=rate;
      for (let i=0;i<ticks;i++) {
        observe(plan,adaptive,world,ship,p,1,1/30,0.5);
        world.Time+=1/30;
      }
    }
    fly(target,1,15);
    assert.equal(action(plan),'Free');
    if (gap==='timeout') world.Time+=13;
    if (gap==='cover') rock(world.Asteroids,0,0,95,0,0,0,10,0,1,0,0,0,0.5,0.5,0.5,0);
    if (gap==='sensors') {
      ship.Systems.Faults[5]=2;
      ship.Position=z(300);
    }
    fly(target,0,6);
    world.Asteroids.Count=0;
    ship.Systems.Faults[5]=0;
    ship.Position=z(190);
    fly(gap==='swap'?{...target}:target,1,15);
    assert.equal(action(plan),gap==='none'?'Cut':'Free',gap);
    fly(target,-1,1);
    assert.equal(action(plan),'Free');
  }
});

test('lab presets affect actual flights and mirror without changing earlier classic configurations', () => {
  const side = {Hull:2,Kit:0,Count:1,Skill:1};
  const run = (Seed,Blue,Red) => simulate({Seed,Blue,Red});
  const baseline = run(2602,side,side);
  assert.deepEqual(run(2602,{...side,Style:0},{...side,Style:0}),baseline);
  for (const Style of [offensive,defensive,adaptive]) {
    const variant={...side,Style};
    const one=run(2602,variant,side), two=run(2603,side,variant);
    assert.equal(one.ticks,two.ticks);
    assert.deepEqual(one.blue,two.red);
    assert.deepEqual(one.red,two.blue);
    assert.equal(one.outcome,[0,2,1,3][two.outcome]);
    assert.ok([2602,2604,2606,2608].some(seed=>run(seed,variant,side).ticks!==run(seed,side,side).ticks));
  }
});
