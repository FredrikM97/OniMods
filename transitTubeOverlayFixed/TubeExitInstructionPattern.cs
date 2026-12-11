using System;
using System.Reflection.Emit;

namespace TransitTubeOverlay
{
    internal static class TubeExitInstructionPattern
    {
        public static bool MatchesTubeTypeCheck(
            string fieldName,
            OpCode constantOpcode,
            object constantOperand,
            OpCode branchOpcode,
            int tubeNavType)
        {
            return fieldName == "endNavType" &&
                   TryReadInt32(constantOpcode, constantOperand, out int value) &&
                   value == tubeNavType &&
                   (branchOpcode == OpCodes.Beq || branchOpcode == OpCodes.Beq_S);
        }

        private static bool TryReadInt32(OpCode opcode, object operand, out int value)
        {
            if (opcode == OpCodes.Ldc_I4_M1)
            {
                value = -1;
                return true;
            }

            if (opcode == OpCodes.Ldc_I4_0)
                value = 0;
            else if (opcode == OpCodes.Ldc_I4_1)
                value = 1;
            else if (opcode == OpCodes.Ldc_I4_2)
                value = 2;
            else if (opcode == OpCodes.Ldc_I4_3)
                value = 3;
            else if (opcode == OpCodes.Ldc_I4_4)
                value = 4;
            else if (opcode == OpCodes.Ldc_I4_5)
                value = 5;
            else if (opcode == OpCodes.Ldc_I4_6)
                value = 6;
            else if (opcode == OpCodes.Ldc_I4_7)
                value = 7;
            else if (opcode == OpCodes.Ldc_I4_8)
                value = 8;
            else if (opcode == OpCodes.Ldc_I4 && operand is int intOperand)
                value = intOperand;
            else if (opcode == OpCodes.Ldc_I4_S && operand is sbyte shortOperand)
                value = shortOperand;
            else
            {
                value = default;
                return false;
            }

            return true;
        }
    }
}
