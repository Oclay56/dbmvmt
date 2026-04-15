export interface MovementParameter {
  key: string;
  label: string;
  description?: string;
  recommended?: string;
  value: number;
  min: number;
  max: number;
  step: number;
  unit?: string;
}

export interface DBMVMTConfig {
  ForwardDiagonalAngleDeg: number;
  BackwardDiagonalAngleDeg: number;
  Smoothing: number;
  Deadzone: number;
  OutputEpsilon: number;
  CurveStrength: number;
  OutputEpsilonHysteresis: number;
  AccelerationPerSecond: number;
  DecelerationPerSecond: number;
  TurnResponseBoost: number;
  TurnAngleThresholdDeg: number;
  TurnHysteresisDeg: number;
  LateralResponseMultiplier: number;
  ForwardResponseMultiplier: number;
  EngageResponseMultiplier: number;
  ReleaseResponseMultiplier: number;
  TurnResponseMultiplier: number;
  MaxTurnRateDegPerSec: number;
  AntiDeadzone: number;
}

export type ResponseCurve = 'linear' | 'expo' | 'power';
export type Theme = 'dark' | 'light';

export interface AppState {
  config: DBMVMTConfig;
  responseCurve: ResponseCurve;
  theme: Theme;
  hasChanges: boolean;
  statusMessage: string;
}

export const OG_PRESET: DBMVMTConfig = {
  ForwardDiagonalAngleDeg: 63.0,
  BackwardDiagonalAngleDeg: 135.0,
  Smoothing: 0.10,
  Deadzone: 0.05,
  OutputEpsilon: 0.020,
  CurveStrength: 1.25,
  OutputEpsilonHysteresis: 0.010,
  AccelerationPerSecond: 9.0,
  DecelerationPerSecond: 13.0,
  TurnResponseBoost: 2.0,
  TurnAngleThresholdDeg: 35.0,
  TurnHysteresisDeg: 5.0,
  LateralResponseMultiplier: 1.0,
  ForwardResponseMultiplier: 1.0,
  EngageResponseMultiplier: 1.0,
  ReleaseResponseMultiplier: 1.0,
  TurnResponseMultiplier: 1.0,
  MaxTurnRateDegPerSec: 2160.0,
  AntiDeadzone: 0.0,
};

export const PARAMETER_DEFINITIONS: Omit<MovementParameter, 'value'>[] = [
  {
    key: 'ForwardDiagonalAngleDeg',
    label: 'Forward Diagonal Angle',
    description: 'Controls W+A/W+D forward strafe cut angle.',
    recommended: '62-65 deg (63 baseline)',
    min: 1.0,
    max: 89.0,
    step: 0.1,
    unit: 'deg'
  },
  {
    key: 'BackwardDiagonalAngleDeg',
    label: 'Backward Diagonal Angle',
    description: 'Controls S+A/S+D backward strafe cut angle.',
    recommended: '135-142 deg',
    min: 91.0,
    max: 179.0,
    step: 0.1,
    unit: 'deg'
  },
  {
    key: 'Smoothing',
    label: 'Smoothing',
    description: 'Blends movement transitions; lower is snappier.',
    recommended: '0.02-0.08',
    min: 0.0,
    max: 0.99,
    step: 0.01
  },
  {
    key: 'Deadzone',
    label: 'Deadzone',
    description: 'Ignores tiny output near center to reduce wobble.',
    recommended: '0.02-0.06',
    min: 0.0,
    max: 0.95,
    step: 0.01
  },
  {
    key: 'OutputEpsilon',
    label: 'Output Epsilon',
    description: 'Zeros very small output to prevent drift.',
    recommended: '0.008-0.020',
    min: 0.0,
    max: 0.25,
    step: 0.001
  },
  {
    key: 'CurveStrength',
    label: 'Curve Strength',
    description: 'How strong the selected response curve feels.',
    recommended: 'Power: 1.0-1.4, Expo: 1.0-1.2',
    min: 0.01,
    max: 8.0,
    step: 0.01
  },
  {
    key: 'OutputEpsilonHysteresis',
    label: 'Output Epsilon Hysteresis',
    description: 'Buffer before re-enabling output after zero latch.',
    recommended: '0.003-0.012',
    min: 0.0,
    max: 0.25,
    step: 0.001
  },
  {
    key: 'AccelerationPerSecond',
    label: 'Acceleration Per Second',
    description: 'How fast movement ramps up from idle.',
    recommended: '14-24 /s',
    min: 0.1,
    max: 80.0,
    step: 0.1
  },
  {
    key: 'DecelerationPerSecond',
    label: 'Deceleration Per Second',
    description: 'How fast movement drops when releasing keys.',
    recommended: '20-35 /s',
    min: 0.1,
    max: 80.0,
    step: 0.1
  },
  {
    key: 'TurnResponseBoost',
    label: 'Turn Response Boost',
    description: 'Extra snap applied during sharp direction changes.',
    recommended: '2.0-3.5',
    min: 1.0,
    max: 10.0,
    step: 0.1
  },
  {
    key: 'TurnAngleThresholdDeg',
    label: 'Turn Angle Threshold',
    description: 'Minimum angle delta to trigger turn response phase.',
    recommended: '28-45 deg',
    min: 0.0,
    max: 179.0,
    step: 1.0,
    unit: 'deg'
  },
  {
    key: 'TurnHysteresisDeg',
    label: 'Turn Hysteresis',
    description: 'Stabilizes turn mode to avoid rapid flicker.',
    recommended: '2-6 deg',
    min: 0.0,
    max: 45.0,
    step: 0.1,
    unit: 'deg'
  },
  {
    key: 'LateralResponseMultiplier',
    label: 'Lateral Response Multiplier',
    description: 'Scales left/right strafe response speed.',
    recommended: '0.90-1.20 (1.00 neutral)',
    min: 0.25,
    max: 4.0,
    step: 0.01
  },
  {
    key: 'ForwardResponseMultiplier',
    label: 'Forward Response Multiplier',
    description: 'Scales forward/back response speed.',
    recommended: '0.90-1.20 (1.00 neutral)',
    min: 0.25,
    max: 4.0,
    step: 0.01
  },
  {
    key: 'EngageResponseMultiplier',
    label: 'Engage Response Multiplier',
    description: 'Extra response only while pressing into movement.',
    recommended: '1.00-1.30',
    min: 0.25,
    max: 4.0,
    step: 0.01
  },
  {
    key: 'ReleaseResponseMultiplier',
    label: 'Release Response Multiplier',
    description: 'Extra response only while releasing to idle.',
    recommended: '1.10-1.50',
    min: 0.25,
    max: 4.0,
    step: 0.01
  },
  {
    key: 'TurnResponseMultiplier',
    label: 'Turn Response Multiplier',
    description: 'Multiplier applied while turn mode is active.',
    recommended: '1.00-1.35',
    min: 0.25,
    max: 4.0,
    step: 0.01
  },
  {
    key: 'MaxTurnRateDegPerSec',
    label: 'Max Turn Rate',
    description: 'Hard cap on direction rotation speed.',
    recommended: '1800-3000 deg/s',
    min: 90.0,
    max: 10000.0,
    step: 10.0,
    unit: 'deg/s'
  },
  {
    key: 'AntiDeadzone',
    label: 'Anti-Deadzone',
    description: 'Lifts non-zero output to avoid sticky startup.',
    recommended: '0.03-0.08',
    min: 0.0,
    max: 0.30,
    step: 0.001
  },
];
