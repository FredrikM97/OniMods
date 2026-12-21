using System.Collections.Generic;

namespace AutoFillingCritterDropoffs
{
    public sealed partial class CritterRequests
    {
        private readonly List<int> selectionHeap = new List<int>();
        private readonly List<int> heapPositions = new List<int>();

        private bool EarlierCandidate(int left, int right)
        {
            Candidate a = candidates[left];
            Candidate b = candidates[right];
            if (a.AvailableDestinationCount != b.AvailableDestinationCount)
                return a.AvailableDestinationCount < b.AvailableDestinationCount;
            if (a.Existing != b.Existing)
                return a.Existing;
            return left < right;
        }

        private void BuildSelectionHeap(Destination destination)
        {
            foreach (int index in destination.CandidateIndices)
            {
                if (!accountedFor.Contains(candidates[index].Prefab))
                {
                    heapPositions[index] = selectionHeap.Count;
                    selectionHeap.Add(index);
                }
            }
            for (int i = selectionHeap.Count / 2 - 1; i >= 0; i--)
                SiftDown(i);
        }

        private void SwapCandidates(int left, int right)
        {
            int index = selectionHeap[left];
            selectionHeap[left] = selectionHeap[right];
            selectionHeap[right] = index;
            heapPositions[index] = right;
            heapPositions[selectionHeap[left]] = left;
        }

        private void SiftUp(int position)
        {
            while (position > 0)
            {
                int parent = (position - 1) / 2;
                if (!EarlierCandidate(selectionHeap[position], selectionHeap[parent]))
                    break;
                SwapCandidates(position, parent);
                position = parent;
            }
        }

        private void SiftDown(int position)
        {
            while (position < selectionHeap.Count / 2)
            {
                int child = position * 2 + 1;
                if (child + 1 < selectionHeap.Count &&
                    EarlierCandidate(selectionHeap[child + 1], selectionHeap[child]))
                    child++;
                if (!EarlierCandidate(selectionHeap[child], selectionHeap[position]))
                    break;
                SwapCandidates(position, child);
                position = child;
            }
        }

        private int PopCandidate()
        {
            int index = selectionHeap[0];
            SwapCandidates(0, selectionHeap.Count - 1);
            selectionHeap.RemoveAt(selectionHeap.Count - 1);
            heapPositions[index] = -1;
            SiftDown(0);
            return index;
        }

        private void ClearSelectionHeap()
        {
            foreach (int index in selectionHeap)
                heapPositions[index] = -1;
            selectionHeap.Clear();
        }
    }
}
