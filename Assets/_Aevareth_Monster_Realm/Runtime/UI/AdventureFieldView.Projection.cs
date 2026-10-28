using System;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class AdventureFieldView
    {
        [SerializeField] private Image[] _stopDirections = Array.Empty<Image>();
        private bool[] _projectedNodes = Array.Empty<bool>();
        private int[] _projectionSlots = Array.Empty<int>();
        private Vector2[] _screenNodes = Array.Empty<Vector2>();
        private readonly Vector2[] _edgeSlots = new Vector2[64];
        private readonly bool[] _usedEdgeSlots = new bool[64];
        private Rect _edgeBounds;
        private int _edgeCount;

        private void ResetProjection()
        {
            Array.Resize(ref _projectedNodes, _stopRoots.Length);
            Array.Resize(ref _projectionSlots, _stopRoots.Length);
            Array.Resize(ref _screenNodes, _stopRoots.Length);
            for (int i = 0; i < _projectionSlots.Length; i++) _projectionSlots[i] = -1;
        }

        private void ProjectStops(float scale)
        {
            if (_camera == null || _current == null || _map == null) return;
            Rect safe = _camera.UsableArea;
            float horizontal = Mathf.Min(150f,safe.width*.2f), bottom = Mathf.Min(120f,safe.height*.3f), top = Mathf.Min(140f,safe.height*.4f);
            Rect edge = Rect.MinMaxRect(safe.xMin+horizontal,safe.yMin+bottom,safe.xMax-horizontal,safe.yMax-top);
            float perimeter = Mathf.Max(1f,2f*(edge.width+edge.height));
            int slots = Mathf.Clamp(Mathf.FloorToInt(perimeter/180f),Mathf.Max(1,_displayedNodes.Length),_edgeSlots.Length);
            if (_edgeBounds != edge || _edgeCount != slots)
            {
                _edgeBounds = edge; _edgeCount = slots;
                for (int i=0;i<_projectionSlots.Length;i++) _projectionSlots[i]=-1;
            }
            Array.Clear(_usedEdgeSlots,0,_usedEdgeSlots.Length);
            for (int i=0;i<slots;i++)
            {
                float t=perimeter*i/slots;
                if(t<edge.width)_edgeSlots[i]=new Vector2(edge.xMin+t,edge.yMax);
                else if((t-=edge.width)<edge.height)_edgeSlots[i]=new Vector2(edge.xMax,edge.yMax-t);
                else if((t-=edge.height)<edge.width)_edgeSlots[i]=new Vector2(edge.xMax-t,edge.yMin);
                else _edgeSlots[i]=new Vector2(edge.xMin,edge.yMin+t-edge.width);
            }
            for (int i=0;i<_displayedNodes.Length;i++)
            {
                _screenNodes[i]=_content.anchoredPosition+GetNodePosition(_displayedNodes[i].Id)*scale;
                _projectedNodes[i]=_displayedNodes[i]!=_current&&!edge.Contains(_screenNodes[i]);
                if (!_projectedNodes[i]) _projectionSlots[i]=-1;
                else if (_projectionSlots[i]>=0) _usedEdgeSlots[_projectionSlots[i]]=true;
            }
            for (int i=0;i<_displayedNodes.Length;i++)
            {
                var root=_stopRoots[i]; if(root==null||!root.gameObject.activeSelf)continue;
                bool projected=_projectedNodes[i];
                if(projected)
                {
                    if(_projectionSlots[i]<0)
                    {
                        float nearest=float.PositiveInfinity;int selected=-1;
                        for(int slot=0;slot<slots;slot++)
                        {
                            if(_usedEdgeSlots[slot])continue;
                            float distance=(_edgeSlots[slot]-_screenNodes[i]).sqrMagnitude;
                            if(distance>=nearest)continue;nearest=distance;selected=slot;
                        }
                        _projectionSlots[i]=selected;_usedEdgeSlots[selected]=true;
                    }
                    if(root.parent!=_scroll.viewport)root.SetParent(_scroll.viewport,false);
                    root.anchoredPosition=_edgeSlots[_projectionSlots[i]];root.localScale=Vector3.one*.85f;
                }
                else
                {
                    if(root.parent!=_content)root.SetParent(_content,false);
                    root.anchoredPosition=GetNodePosition(_displayedNodes[i].Id);root.localScale=Vector3.one*Mathf.Max(1f,.85f/scale);
                }
                if(i<_stopDirections.Length&&_stopDirections[i]!=null)
                {
                    _stopDirections[i].gameObject.SetActive(projected);
                    Vector2 direction=_screenNodes[i]-root.anchoredPosition;
                    if(projected)_stopDirections[i].rectTransform.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(direction.y,direction.x)*Mathf.Rad2Deg);
                }
                if(i<_stopRings.Length&&_stopRings[i]!=null)_stopRings[i].gameObject.SetActive(!projected);
                var shadow=root.Find("Landing Edge");if(shadow!=null)shadow.gameObject.SetActive(!projected);
            }
        }
    }
}
